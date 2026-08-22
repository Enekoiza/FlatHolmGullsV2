namespace Infrastructure.Storage;

using Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

public sealed class FileSystemEmbedStorage : IEmbedStorage
{
    private readonly string rootPath;
    private readonly ILogger<FileSystemEmbedStorage> logger;

    public FileSystemEmbedStorage(IOptions<EmbedStorageOptions> options, ILogger<FileSystemEmbedStorage> logger)
    {
        this.rootPath = options.Value.RootPath;
        this.logger = logger;

        if (string.IsNullOrWhiteSpace(this.rootPath))
        {
            throw new InvalidOperationException("EmbedStorage:RootPath is not configured.");
        }

        Directory.CreateDirectory(this.rootPath);
    }

    public async Task<string> SaveAsync(EmbedContent embed, CancellationToken cancellationToken)
    {
        var fileName = $"{DateTime.UtcNow:yyyyMMddHHmmss}_{Guid.NewGuid():N}.html";
        var fullPath = Path.Combine(this.rootPath, fileName);

        await File.WriteAllBytesAsync(fullPath, embed.Content, cancellationToken);
        this.logger.LogInformation("Stored news embed {FileName}", fileName);

        return fileName;
    }

    public Task<StoredEmbed?> OpenAsync(string fileName, CancellationToken cancellationToken)
    {
        var safeName = Path.GetFileName(fileName);
        var fullPath = Path.Combine(this.rootPath, safeName);

        try
        {
            // Open directly rather than checking File.Exists first — a file deleted between the
            // check and the open would otherwise surface as an unhandled FileNotFoundException
            // (500) instead of the 404 a missing embed warrants.
            Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
            return Task.FromResult<StoredEmbed?>(new StoredEmbed(stream, safeName));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return Task.FromResult<StoredEmbed?>(null);
        }
    }

    public Task DeleteAsync(string fileName, CancellationToken cancellationToken)
    {
        var safeName = Path.GetFileName(fileName);

        try
        {
            File.Delete(Path.Combine(this.rootPath, safeName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Best-effort — an orphaned file (the smaller problem) beats masking the DB change
            // that triggered this cleanup (the bigger one). Mirrors FileSystemPhotoStorage.TryDelete.
            this.logger.LogWarning(ex, "Failed to delete orphaned embed {FileName}", safeName);
        }

        return Task.CompletedTask;
    }
}
