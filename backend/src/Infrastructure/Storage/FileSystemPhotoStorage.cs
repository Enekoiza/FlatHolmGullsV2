namespace Infrastructure.Storage;

using Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

public sealed class FileSystemPhotoStorage : IPhotoStorage
{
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

    public Task DeleteAsync(string fileName, CancellationToken cancellationToken)
    {
        var safeName = Path.GetFileName(fileName);
        var fullPath = Path.Combine(this.rootPath, safeName);

        try
        {
            File.Delete(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort cleanup after a failed submission — if the delete itself fails
            // (e.g. the file is locked or read-only), an orphaned file is a smaller problem
            // than masking the original database error that triggered this cleanup.
            this.logger.LogWarning(ex, "Failed to delete orphaned photo {FileName}", safeName);
        }

        return Task.CompletedTask;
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
