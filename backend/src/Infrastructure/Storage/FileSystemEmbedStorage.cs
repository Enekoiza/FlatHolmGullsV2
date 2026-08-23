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
        // probeWritable: false — this constructor runs per request (AddScoped); the
        // create-and-write-probe already ran once at startup via AddInfrastructure. This call
        // still re-validates the path shape (cheap, string-only) in case Options ever gets
        // reloaded with a bad value after startup.
        this.rootPath = StorageRootPath.Require(EmbedStorageOptions.SectionName, options.Value.RootPath, probeWritable: false);
        this.logger = logger;

        Directory.CreateDirectory(this.rootPath);
    }

    public async Task<string> SaveAsync(EmbedContent embed, CancellationToken cancellationToken)
    {
        var timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture);
        var fileName = $"{timestamp}_{Guid.NewGuid():N}.html";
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
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return Task.FromResult<StoredEmbed?>(null);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The name-shape check above should make this branch redundant in practice — it's
            // cheap insurance against whatever platform-specific case (an OS-reserved name, a
            // permissions/disk fault) it might have missed. Logged, unlike the plain-missing case
            // above: a systemic failure here (e.g. the embeds directory losing its permissions)
            // would otherwise 404 every embed on the site with nothing to distinguish it from an
            // ordinary miss.
            this.logger.LogWarning(ex, "Failed to open embed {FileName}", safeName);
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

    [System.Text.RegularExpressions.GeneratedRegex(@"^[0-9]{14}_[0-9a-f]{32}\.html$")]
    private static partial System.Text.RegularExpressions.Regex EmbedFileName();
}
