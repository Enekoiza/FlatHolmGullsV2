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

    // A source photo that fails to decode as an image writes this zero-byte marker next to
    // where its thumbnail would have gone, so the (public, anonymous) thumbnail endpoint doesn't
    // re-attempt a full decode of the same undecodable file on every subsequent request.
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
        this.rootPath = options.Value.RootPath;
        this.logger = logger;

        if (string.IsNullOrWhiteSpace(this.rootPath))
        {
            throw new InvalidOperationException("PhotoStorage:RootPath is not configured.");
        }

        Directory.CreateDirectory(this.rootPath);
        this.thumbnailPath = Path.Combine(this.rootPath, ThumbnailDirectoryName);
        Directory.CreateDirectory(this.thumbnailPath);
    }

    public async Task<string> SaveAsync(PhotoContent photo, CancellationToken cancellationToken)
    {
        var extension = ResolveExtension(photo.OriginalFileName, photo.ContentType);
        var fileName = $"{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(this.rootPath, fileName);

        await File.WriteAllBytesAsync(fullPath, photo.Content, cancellationToken);
        this.logger.LogInformation("Stored sighting photo {FileName}", fileName);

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
    }

    public async Task<StoredPhoto?> OpenThumbnailAsync(string fileName, CancellationToken cancellationToken)
    {
        var safeName = Path.GetFileName(fileName);
        var thumbFullPath = this.ThumbnailFullPath(safeName);
        var negativeMarkerPath = thumbFullPath + NegativeMarkerSuffix;

        if (!File.Exists(thumbFullPath) && !File.Exists(negativeMarkerPath))
        {
            // The generation itself deliberately ignores the caller's cancellationToken (see
            // GenerateThumbnailGatedAsync) — once multiple callers are waiting on the same Lazy,
            // one caller's disconnect must not abort the shared work the others still need.
            var generation = ThumbnailGenerations.GetOrAdd(
                thumbFullPath,
                _ => new Lazy<Task<bool>>(() => this.GenerateThumbnailGatedAsync(safeName, thumbFullPath, negativeMarkerPath)));
            try
            {
                await generation.Value;
            }
            finally
            {
                // Only ever removes the entry this call added/observed — a Lazy<T> that's
                // already running or completed is unaffected by another caller's removal.
                ThumbnailGenerations.TryRemove(thumbFullPath, out _);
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
            return null;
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
        Path.Combine(this.thumbnailPath, Path.GetFileNameWithoutExtension(safeName) + ".jpg");

    private async Task<bool> GenerateThumbnailGatedAsync(string safeName, string destinationPath, string negativeMarkerPath)
    {
        await ThumbnailGenerationGate.WaitAsync();
        try
        {
            return await this.TryGenerateThumbnailAsync(safeName, destinationPath, negativeMarkerPath);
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

        var tempPath = $"{destinationPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (original.Content)
            {
                using var image = await Image.LoadAsync<Rgba32>(original.Content, CancellationToken.None);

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

            return true;
        }
        catch (Exception ex) when (ex is ImageFormatException or EndOfStreamException or InvalidMemoryOperationException)
        {
            this.logger.LogWarning(ex, "Could not decode {FileName} as an image; serving the original instead", safeName);
            await File.Create(negativeMarkerPath).DisposeAsync();
            return false;
        }
        finally
        {
            this.TryDelete(tempPath, "temp thumbnail");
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
