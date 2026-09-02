namespace Infrastructure.Storage;

using System.Collections.Concurrent;
using Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Memory;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

public sealed class FileSystemPhotoStorage : IPhotoStorage
{
    // Comfortably covers every grid tile size AdminGallery.tsx renders, including 2x-DPR
    // displays, without shipping a full-resolution original (up to 5MB) for a ~250px tile.
    private const int ThumbnailMaxDimension = 500;
    private const int ThumbnailJpegQuality = 78;
    private const string ThumbnailDirectoryName = "thumbs";

    // Bumping either constant changes what a cached file on disk actually represents, so both
    // are baked into the marker suffix and the ETag (see PhotoEndpoints) — old thumbnails/markers
    // simply miss the new name and get regenerated rather than being served (or cached) as if
    // they matched the new settings.
    private const string ThumbnailVersionTag = "v1-500-78";

    // A source photo that fails to decode as an image writes this zero-byte marker next to
    // where its thumbnail would have gone, so the (public, anonymous) thumbnail endpoint doesn't
    // re-attempt a full decode of the same undecodable file on every subsequent request. Only
    // written for a definitively-undecodable file (ImageFormatException) — never for a transient
    // resource failure (see the catch clauses in TryGenerateThumbnailAsync), which should be
    // retried rather than permanently written off.
    private const string NegativeMarkerSuffix = ".nothumb";

    // Comfortably above real phone camera output (including 48-108MP modes — an iPhone 16 Pro's
    // 48MP shot is already 2% under a 50M budget) while still bounding worst-case decode memory
    // (Rgba32 = 4 bytes/px, so this caps a single decode around 400MB) — checked against
    // MaxFileSizeBytes-capped, magic-byte-validated files already, so this exists purely to
    // reject a small file that decompresses into a huge pixel buffer (e.g. a 1MB PNG that decodes
    // to 25000x25000) before any decode is attempted, backstopped by the process-wide
    // MemoryAllocator limit configured in DependencyInjection.
    private const long MaxDecodablePixels = 100_000_000;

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
            // it failed *transiently* (see the EndOfStreamException/InvalidMemoryOperationException
            // catch below, which deliberately writes no marker so a later request can retry) —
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
        this.TryDelete(Path.Combine(this.rootPath, safeName), "photo");
        this.TryDelete(thumbFullPath, "thumbnail");
        this.TryDelete(thumbFullPath + NegativeMarkerSuffix, "thumbnail negative marker");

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
            // A cheap header-only read before committing to a full decode — rejects a small file
            // that decompresses into a huge pixel buffer (e.g. a 1MB PNG claiming 25000x25000)
            // without ever allocating that buffer. Anything that fails to even identify is exactly
            // as undecodable as a full decode failing, so it's treated the same way below.
            var info = await Image.IdentifyAsync(source, CancellationToken.None);
            if ((long)info.Width * info.Height > MaxDecodablePixels)
            {
                // A photo's dimensions don't change, so this is exactly as permanent a property
                // of the file as an undecodable format — marked the same way, so a legitimately
                // huge (if unlikely) upload still falls back to serving its original on every
                // subsequent request instead of 404ing forever.
                this.logger.LogWarning(
                    "Refusing to generate a thumbnail for {FileName}: {Width}x{Height} exceeds the decodable pixel budget",
                    safeName, info.Width, info.Height);
                await this.WriteNegativeMarkerAsync(safeName, negativeMarkerPath);
                return false;
            }

            if (source.CanSeek)
            {
                source.Position = 0;
            }

            using (var image = await Image.LoadAsync<Rgba32>(source, CancellationToken.None))
            {
                image.Mutate(x => x
                    .AutoOrient() // Must run before Resize — phone photos routinely carry an EXIF
                                  // orientation tag ImageSharp does not apply automatically on decode.
                    .Resize(new ResizeOptions { Mode = ResizeMode.Max, Size = new Size(ThumbnailMaxDimension, ThumbnailMaxDimension) })
                    .BackgroundColor(Color.White)); // JPEG has no alpha channel — flatten any transparency onto white.

                // Dropped rather than preserved (ImageSharp's default): the original already
                // exposes any embedded GPS/EXIF data via the public /photos/{name} route, but
                // there's no reason for the thumbnail to carry a second, redundant copy of it.
                image.Metadata.ExifProfile = null;

                await image.SaveAsync(tempPath, new JpegEncoder { Quality = ThumbnailJpegQuality }, CancellationToken.None);
            }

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
        catch (ImageFormatException ex)
        {
            // Definitively not a decodable image — this file will never succeed no matter how
            // many times it's retried, so (and only so) it's worth permanently marking.
            this.logger.LogWarning(ex, "Could not decode {FileName} as an image; serving the original instead", safeName);
            await this.WriteNegativeMarkerAsync(safeName, negativeMarkerPath);
            return false;
        }
        catch (Exception ex) when (ex is EndOfStreamException or InvalidMemoryOperationException)
        {
            // Transient/resource conditions (a truncated read, the allocator refusing a large-but-
            // legitimate allocation under load) rather than a property of the file itself — no
            // marker, so a later request (with more headroom, or after the underlying cause is
            // fixed) gets to try again instead of being written off forever.
            this.logger.LogWarning(ex, "Could not generate a thumbnail for {FileName}; will retry on a later request", safeName);
            return false;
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
