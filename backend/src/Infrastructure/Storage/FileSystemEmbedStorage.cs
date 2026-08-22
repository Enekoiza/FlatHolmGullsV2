namespace Infrastructure.Storage;

using Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

public sealed partial class FileSystemEmbedStorage : IEmbedStorage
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

        // Every name this storage itself hands out matches this shape exactly (see SaveAsync) —
        // anything else can only be a client-supplied name that was never uploaded, so it's
        // rejected as a 404 before ever touching the filesystem. Also bounds the path length,
        // which is what made the IOException/PathTooLongException below reachable at all.
        if (!EmbedFileName().IsMatch(safeName))
        {
            return Task.FromResult<StoredEmbed?>(null);
        }

        var fullPath = Path.Combine(this.rootPath, safeName);

        try
        {
            // Open directly rather than checking File.Exists first — a file deleted between the
            // check and the open would otherwise surface as an unhandled FileNotFoundException
            // (500) instead of the 404 a missing embed warrants.
            Stream stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
            return Task.FromResult<StoredEmbed?>(new StoredEmbed(stream, safeName));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException
            or IOException or UnauthorizedAccessException)
        {
            // The name-shape check above should make this filesystem-edge-case catch redundant
            // in practice, but it's cheap insurance against whatever platform-specific case (an
            // OS-reserved name, an unusual path length limit) it might have missed — the
            // alternative is a 500 plus a logged error for what's still just a "not found".
            return Task.FromResult<StoredEmbed?>(null);
        }
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"^\d{14}_[0-9a-f]{32}\.html$")]
    private static partial System.Text.RegularExpressions.Regex EmbedFileName();
}
