namespace Infrastructure.Storage;

using Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

public sealed class FileSystemPhotoStorage : IPhotoStorage
{
    // Comfortably covers every grid tile size AdminGallery.tsx renders, including 2x-DPR
    // displays, without shipping a full-resolution original (up to 5MB) for a ~250px tile.
    private const int ThumbnailMaxDimension = 500;
    private const int ThumbnailJpegQuality = 78;
    private const string ThumbnailDirectoryName = "thumbs";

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

        if (!File.Exists(thumbFullPath))
        {
            var generated = await this.TryGenerateThumbnailAsync(safeName, thumbFullPath, cancellationToken);
            if (!generated)
            {
                // Not decodable as an image (or the original is missing) — fall back to the
                // original rather than a broken thumbnail; OpenAsync applies its own 404 handling.
                return await this.OpenAsync(safeName, cancellationToken);
            }
        }

        try
        {
            Stream stream = new FileStream(thumbFullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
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
        this.TryDelete(Path.Combine(this.rootPath, safeName), "photo");
        this.TryDelete(this.ThumbnailFullPath(safeName), "thumbnail");

        return Task.CompletedTask;
    }

    private string ThumbnailFullPath(string safeName) =>
        Path.Combine(this.thumbnailPath, Path.GetFileNameWithoutExtension(safeName) + ".jpg");

    private async Task<bool> TryGenerateThumbnailAsync(string safeName, string destinationPath, CancellationToken cancellationToken)
    {
        var original = await this.OpenAsync(safeName, cancellationToken);
        if (original is null)
        {
            return false;
        }

        await using (original.Content)
        {
            try
            {
                using var image = await Image.LoadAsync<Rgba32>(original.Content, cancellationToken);
                image.Mutate(x => x
                    .Resize(new ResizeOptions { Mode = ResizeMode.Max, Size = new Size(ThumbnailMaxDimension, ThumbnailMaxDimension) })
                    .BackgroundColor(Color.White)); // JPEG has no alpha channel — flatten any transparency onto white.

                // Write to a per-request temp name and rename into place — a concurrent request
                // for the same never-yet-thumbnailed photo generates its own temp file rather
                // than reading a partially-written one, and the rename is atomic on both Windows
                // and Linux.
                var tempPath = $"{destinationPath}.{Guid.NewGuid():N}.tmp";
                await image.SaveAsync(tempPath, new JpegEncoder { Quality = ThumbnailJpegQuality }, cancellationToken);
                File.Move(tempPath, destinationPath, overwrite: true);
                return true;
            }
            catch (Exception ex) when (ex is UnknownImageFormatException or InvalidImageContentException)
            {
                this.logger.LogWarning(ex, "Could not decode {FileName} as an image; serving the original instead", safeName);
                return false;
            }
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
