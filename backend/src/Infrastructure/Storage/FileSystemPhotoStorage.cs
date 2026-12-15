namespace Infrastructure.Storage;

using System.Collections.Concurrent;
using System.Globalization;
using Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

public sealed class FileSystemPhotoStorage : IPhotoStorage
{
    private const string ThumbnailDirectoryName = "thumbs";

    // Built from SkiaThumbnailRenderer's size and quality, so changing either automatically
    // changes the cache file name and therefore the ETag (see PhotoEndpoints) — old
    // thumbnails/markers then miss and are regenerated. Bump the "v1" prefix by hand only when
    // the rendering output changes in some other way.
    private static readonly string ThumbnailVersionTag = string.Create(
        CultureInfo.InvariantCulture,
        $"v1-{SkiaThumbnailRenderer.MaxDimension}-{SkiaThumbnailRenderer.JpegQuality}");

    // A source photo that fails to decode as an image writes this zero-byte marker next to
    // where its thumbnail would have gone, so the (public, anonymous) thumbnail endpoint doesn't
    // re-attempt a full decode of the same undecodable file on every subsequent request. Only
    // written for a permanent failure (see ThumbnailRendering) — never for a transient resource
    // failure, which should be retried rather than permanently written off.
    private const string NegativeMarkerSuffix = ".nothumb";

    // Thumbnail generation runs behind this endpoint via an anonymous route, and photo file
    // names are publicly discoverable through existing /photos/ links — a burst of concurrent
    // requests for photos with no cached thumbnail yet must not each independently decode the
    // full-resolution source (a handful of large sources decoded at once is enough to pressure
    // memory on the small production VPS this deploys to). GetOrAdd collapses concurrent
    // requests for the *same* photo onto one decode; the semaphore bounds how many *different*
    // photos this process will decode at once.
    private static readonly ConcurrentDictionary<string, Lazy<Task<bool>>> ThumbnailGenerations = new();
    private static readonly SemaphoreSlim ThumbnailGenerationGate = new(Math.Max(1, Environment.ProcessorCount));

    // This type is registered AddScoped (one instance per request), so its constructor runs far
    // more often than "process startup" — this flag keeps the temp-file sweep to once per process
    // regardless, rather than an extra directory enumeration on every single request.
    private static int staleTempFilesSwept;


    private static readonly Dictionary<string, string> ContentTypeByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".png"] = "image/png",
        [".webp"] = "image/webp",
    };

    private static readonly Dictionary<string, string> ExtensionByContentType = new(StringComparer.OrdinalIgnoreCase)
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
    };

    private readonly string rootPath;
    private readonly string thumbnailPath;
    private readonly ILogger<FileSystemPhotoStorage> logger;

    public FileSystemPhotoStorage(IOptions<PhotoStorageOptions> options, ILogger<FileSystemPhotoStorage> logger)
    {
        // probeWritable: false — this constructor runs per request (AddScoped); the
        // create-and-write-probe already ran once at startup via AddInfrastructure. This call
        // still re-validates the path shape (cheap, string-only) in case Options ever gets
        // reloaded with a bad value after startup.
        this.rootPath = StorageRootPath.Require(PhotoStorageOptions.SectionName, options.Value.RootPath, probeWritable: false);
        this.logger = logger;

        Directory.CreateDirectory(this.rootPath);
        this.thumbnailPath = Path.Combine(this.rootPath, ThumbnailDirectoryName);
        Directory.CreateDirectory(this.thumbnailPath);

        // A process killed mid-encode (deploy, OOM) leaves its .tmp behind forever otherwise —
        // nothing else ever revisits a thumbnail once it's been generated once.
        this.CleanUpStaleTempFiles();
    }

    public async Task<string> SaveAsync(PhotoContent photo, CancellationToken cancellationToken)
    {
        var extension = ResolveExtension(photo.OriginalFileName, photo.ContentType);
        var fileName = $"{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(this.rootPath, fileName);

        await File.WriteAllBytesAsync(fullPath, photo.Content, cancellationToken);
        this.logger.LogInformation("Stored sighting photo {FileName}", fileName);

        // Best-effort and never allowed to fail the upload: a photo that doesn't get a warm
        // thumbnail here just falls back to the on-demand path (OpenThumbnailAsync) the first
        // time it's requested, exactly like every photo saved before this existed. Routed through
        // the same gate as every other generation — this decode is just as expensive as an
        // on-demand one, and skipping the gate here would let concurrent anonymous submissions
        // (POST /sightings, up to 5 photos each) decode unboundedly many images at once, which is
        // exactly the memory pressure the gate exists to prevent.
        try
        {
            var thumbFullPath = this.ThumbnailFullPath(fileName);
            var negativeMarkerPath = thumbFullPath + NegativeMarkerSuffix;
            await this.RunGatedAsync(
                async () =>
                {
                    await using var source = new MemoryStream(photo.Content, writable: false);
                    return await this.TryGenerateThumbnailFromStreamAsync(source, fileName, thumbFullPath, negativeMarkerPath);
                },
                cancellationToken);
        }
        catch (Exception ex)
        {
            this.logger.LogWarning(ex, "Failed to pre-generate a thumbnail for {FileName}; it will be generated on first request", fileName);
        }

        return fileName;
    }

    public Task<StoredPhoto?> OpenAsync(string fileName, CancellationToken cancellationToken)
    {
        var safeName = Path.GetFileName(fileName);
        var fullPath = Path.Combine(this.rootPath, safeName);

        var contentType = ContentTypeByExtension.GetValueOrDefault(
            Path.GetExtension(safeName),
            "application/octet-stream");

        try
        {
            // Open directly rather than checking File.Exists first — a file deleted between the
            // check and the open (e.g. concurrent admin cleanup) would otherwise surface as an
            // unhandled FileNotFoundException (500) instead of the 404 a missing photo warrants.
            Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
            return Task.FromResult<StoredPhoto?>(new StoredPhoto(stream, contentType, safeName));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return Task.FromResult<StoredPhoto?>(null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Path.GetFileName leaves plenty through that isn't an openable file: the "thumbs"
            // sub-directory that always exists under the root (UnauthorizedAccessException on both
            // Windows and Linux), or a name past the filesystem's length limit (IOException). This
            // route is anonymous, so without this each one would be a 500 with a stack trace.
            // Logged, unlike the plain-missing case above, so a systemic failure (the photo
            // directory losing its permissions) is distinguishable from an ordinary miss.
            // Mirrors FileSystemEmbedStorage.OpenAsync.
            this.logger.LogWarning(ex, "Failed to open photo {FileName}", safeName);
            return Task.FromResult<StoredPhoto?>(null);
        }
    }

    public async Task<StoredPhoto?> OpenThumbnailAsync(string fileName, CancellationToken cancellationToken)
    {
        var safeName = Path.GetFileName(fileName);
        var thumbFullPath = this.ThumbnailFullPath(safeName);
        var negativeMarkerPath = thumbFullPath + NegativeMarkerSuffix;

        if (!File.Exists(thumbFullPath) && !File.Exists(negativeMarkerPath))
        {
            // Checked before touching the dedup dictionary or the generation semaphore — a flood
            // of requests for names that were never uploaded (or already deleted) would otherwise
            // still queue up behind ThumbnailGenerationGate before discovering there's nothing to
            // decode, starving requests for photos that actually exist.
            if (!File.Exists(Path.Combine(this.rootPath, safeName)))
            {
                return null;
            }

            // The generation itself deliberately ignores the caller's cancellationToken (see
            // GenerateThumbnailGatedAsync) — once multiple callers are waiting on the same Lazy,
            // one caller's disconnect must not abort the shared work the others still need. Using
            // WaitAsync(cancellationToken) here only stops *this* caller from waiting any longer;
            // it doesn't touch the shared Task, which keeps running for whoever else is awaiting it.
            var generation = ThumbnailGenerations.GetOrAdd(
                thumbFullPath,
                _ => new Lazy<Task<bool>>(() => this.GenerateThumbnailGatedAsync(safeName, thumbFullPath, negativeMarkerPath)));
            try
            {
                await generation.Value.WaitAsync(cancellationToken);
            }
            finally
            {
                // Only ever removes the entry this call added/observed — a Lazy<T> that's
                // already running or completed is unaffected by another caller's removal.
                ThumbnailGenerations.TryRemove(new KeyValuePair<string, Lazy<Task<bool>>>(thumbFullPath, generation));
            }
        }

        if (File.Exists(negativeMarkerPath))
        {
            // Not decodable as an image — fall back to the original rather than a broken
            // thumbnail; OpenAsync applies its own 404 handling if that's since been deleted too.
            return await this.OpenAsync(safeName, cancellationToken);
        }

        try
        {
            // FileShare.Delete lets a concurrent generation's File.Move(overwrite: true) replace
            // this file out from under an in-progress read on Windows (POSIX rename(2) on the
            // production Linux host never needs this) — without it, that Move throws instead of
            // silently swapping in an equivalent thumbnail.
            Stream stream = new FileStream(
                thumbFullPath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 4096, useAsync: true);
            return new StoredPhoto(stream, "image/jpeg", Path.GetFileName(thumbFullPath));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            // No thumbnail and no negative marker on disk. If a generation just ran, this means
            // it failed *transiently*: SkiaThumbnailRenderer returned
            // ThumbnailRendering.Unavailable (the pixel buffer could not be allocated, or the
            // thumbnail could not be drawn or encoded), and TryGenerateThumbnailFromStreamAsync
            // deliberately writes no marker in that case so a later request can retry —
            // that photo is not broken, just momentarily un-thumbnailable, so the original is the
            // right thing to serve rather than a 404 the photo itself doesn't warrant. The other
            // way to reach this catch — the photo was deleted in the instant between the checks
            // above and this open — is handled the same way: OpenAsync applies its own 404 if the
            // original is gone too.
            return await this.OpenAsync(safeName, cancellationToken);
        }
    }

    public Task DeleteAsync(string fileName, CancellationToken cancellationToken)
    {
        var safeName = Path.GetFileName(fileName);
        var thumbFullPath = this.ThumbnailFullPath(safeName);

        // Every file is attempted even if an earlier one fails, so a retry has less left to do;
        // the failures are then reported together because a file left behind may still be served.
        List<Exception>? failures = null;
        foreach (var path in new[] { Path.Combine(this.rootPath, safeName), thumbFullPath, thumbFullPath + NegativeMarkerSuffix })
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                this.logger.LogWarning(ex, "Failed to delete {FullPath}", path);
                (failures ??= []).Add(ex);
            }
        }

        if (failures is not null)
        {
            throw new IOException($"Could not delete every file of photo '{safeName}'.", new AggregateException(failures));
        }

        return Task.CompletedTask;
    }

    private string ThumbnailFullPath(string safeName) =>
        Path.Combine(this.thumbnailPath, $"{Path.GetFileNameWithoutExtension(safeName)}.{ThumbnailVersionTag}.jpg");

    private Task<bool> GenerateThumbnailGatedAsync(string safeName, string destinationPath, string negativeMarkerPath) =>
        // CancellationToken.None: shared work behind the dedup dictionary — no single waiter's
        // disconnect should stop this from acquiring the gate on everyone's behalf.
        this.RunGatedAsync(() => this.TryGenerateThumbnailAsync(safeName, destinationPath, negativeMarkerPath), CancellationToken.None);

    /// <summary>
    /// Bounds how many *different* photos this process decodes at once, regardless of which of
    /// the two call sites (the on-demand dictionary-deduped path, or <see cref="SaveAsync"/>'s
    /// eager one-shot generation) is asking.
    /// </summary>
    private async Task<bool> RunGatedAsync(Func<Task<bool>> generate, CancellationToken cancellationToken)
    {
        await ThumbnailGenerationGate.WaitAsync(cancellationToken);
        try
        {
            return await generate();
        }
        finally
        {
            ThumbnailGenerationGate.Release();
        }
    }

    private async Task<bool> TryGenerateThumbnailAsync(string safeName, string destinationPath, string negativeMarkerPath)
    {
        // CancellationToken.None throughout: this generation is shared by every caller waiting
        // on the same Lazy<Task<bool>>, including ones that arrive after it started, so no
        // single caller's request lifetime should be able to abort it.
        var original = await this.OpenAsync(safeName, CancellationToken.None);
        if (original is null)
        {
            return false;
        }

        await using (original.Content)
        {
            return await this.TryGenerateThumbnailFromStreamAsync(original.Content, safeName, destinationPath, negativeMarkerPath);
        }
    }

    /// <summary>
    /// Shared by the on-demand path (decoding the just-opened original) and <see cref="SaveAsync"/>
    /// (decoding the bytes already in memory, so a freshly-uploaded photo doesn't wait for its
    /// first grid request to get a cached thumbnail). Never throws for a bad/oversized/undecodable
    /// image — those are all reported via the return value and, where applicable, the negative
    /// marker.
    /// </summary>
    private async Task<bool> TryGenerateThumbnailFromStreamAsync(
        Stream source, string safeName, string destinationPath, string negativeMarkerPath)
    {
        var tempPath = $"{destinationPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            using var buffer = new MemoryStream();
            await source.CopyToAsync(buffer, CancellationToken.None);

            var rendering = SkiaThumbnailRenderer.Render(buffer.GetBuffer().AsSpan(0, (int)buffer.Length));
            if (rendering.Jpeg is null)
            {
                this.logger.LogWarning(
                    "Could not generate a thumbnail for {FileName}: {Reason}; serving the original instead",
                    safeName, rendering.Failure);

                // A permanent failure is marked so the original keeps being served without another
                // decode attempt; a transient one is left unmarked for a later request to retry.
                if (rendering.IsPermanent)
                {
                    await this.WriteNegativeMarkerAsync(safeName, negativeMarkerPath);
                }

                return false;
            }

            await File.WriteAllBytesAsync(tempPath, rendering.Jpeg, CancellationToken.None);

            // A fast-path bail-out for the common case — the real guarantee is the re-check right
            // after the Move below, which is the only thing that can't be raced: DeleteAsync
            // removes the original *before* the thumbnail/marker (see DeleteAsync), so a delete
            // landing in the gap between this check and the Move would otherwise still resurrect
            // a public, anonymously-served, "immutable" thumbnail for a photo that no longer
            // exists, with nothing left to ever clean it up.
            if (!File.Exists(Path.Combine(this.rootPath, safeName)))
            {
                return false;
            }

            try
            {
                File.Move(tempPath, destinationPath, overwrite: true);
            }
            catch (IOException) when (File.Exists(destinationPath))
            {
                // Lost a rare race against a concurrent generation of the same photo (Windows
                // only, via a sharing violation — POSIX rename(2) on the production Linux host
                // is atomic and never throws here); the destination now holds an equivalent
                // thumbnail regardless of which generation's Move actually won.
            }

            // The authoritative check: if the original vanished at any point during the
            // decode/encode/move above — including the instant after the fast-path check just
            // above — this thumbnail must not survive it either.
            if (!File.Exists(Path.Combine(this.rootPath, safeName)))
            {
                this.TryDelete(destinationPath, "thumbnail for a photo deleted mid-generation");
                return false;
            }

            return true;
        }
        finally
        {
            this.TryDelete(tempPath, "temp thumbnail");
        }
    }

    /// <summary>
    /// Writes the marker, then re-checks the original for the same reason the success path
    /// re-checks it after its own <c>File.Move</c> — a concurrent delete could otherwise leave an
    /// orphaned marker for a photo that no longer exists, unreachable by <see cref="DeleteAsync"/>
    /// (which already ran) and never revisited by anything else.
    /// </summary>
    private async Task WriteNegativeMarkerAsync(string safeName, string negativeMarkerPath)
    {
        await File.Create(negativeMarkerPath).DisposeAsync();
        if (!File.Exists(Path.Combine(this.rootPath, safeName)))
        {
            this.TryDelete(negativeMarkerPath, "thumbnail negative marker for a photo deleted mid-generation");
        }
    }

    private void CleanUpStaleTempFiles()
    {
        if (Interlocked.Exchange(ref staleTempFilesSwept, 1) == 1)
        {
            return;
        }

        try
        {
            // Age-gated rather than sweeping every .tmp unconditionally: this runs on whichever
            // request happens to construct the first scoped instance, which can race a completely
            // unrelated generation that's mid-flight at that exact moment — an unconditional sweep
            // could delete that generation's temp file out from under it. A .tmp file is only ever
            // a few seconds old in normal operation; one old enough to matter here can only be a
            // leftover from a process killed mid-encode, never a live one.
            var cutoff = DateTime.UtcNow.AddHours(-1);
            foreach (var tempFile in Directory.EnumerateFiles(this.thumbnailPath, "*.tmp"))
            {
                if (File.GetLastWriteTimeUtc(tempFile) < cutoff)
                {
                    this.TryDelete(tempFile, "stale temp thumbnail");
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            this.logger.LogWarning(ex, "Failed to sweep stale temp thumbnails on startup");
        }
    }

    private void TryDelete(string fullPath, string kind)
    {
        try
        {
            File.Delete(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort cleanup after a failed submission — if the delete itself fails
            // (e.g. the file is locked or read-only), an orphaned file is a smaller problem
            // than masking the original database error that triggered this cleanup.
            this.logger.LogWarning(ex, "Failed to delete orphaned {Kind} {FullPath}", kind, fullPath);
        }
    }

    private static string ResolveExtension(string originalFileName, string contentType)
    {
        var extension = Path.GetExtension(originalFileName);
        if (!string.IsNullOrEmpty(extension) && ContentTypeByExtension.ContainsKey(extension))
        {
            return extension.ToLowerInvariant();
        }

        return ExtensionByContentType.GetValueOrDefault(contentType, ".bin");
    }
}
