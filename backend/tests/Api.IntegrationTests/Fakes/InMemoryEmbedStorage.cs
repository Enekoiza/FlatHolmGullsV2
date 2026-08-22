namespace Api.IntegrationTests.Fakes;

using System.Collections.Concurrent;
using Application.Abstractions;

/// <summary>Replaces disk-backed embed storage with an in-memory dictionary.</summary>
public sealed class InMemoryEmbedStorage : IEmbedStorage
{
    private readonly ConcurrentDictionary<string, byte[]> embeds = new();

    public Task<string> SaveAsync(EmbedContent embed, CancellationToken cancellationToken)
    {
        // Matches FileSystemEmbedStorage's real name shape (timestamp + guid) rather than just a
        // bare guid — tests exercising GET /embeds/{name} through this fake should see the same
        // shape production traffic does, since FileSystemEmbedStorage.OpenAsync now rejects
        // anything that doesn't match it before ever touching the filesystem.
        var timestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss", System.Globalization.CultureInfo.InvariantCulture);
        var storedName = $"{timestamp}_{Guid.NewGuid():N}.html";
        this.embeds[storedName] = embed.Content;
        return Task.FromResult(storedName);
    }

    public Task<StoredEmbed?> OpenAsync(string fileName, CancellationToken cancellationToken)
    {
        if (!this.embeds.TryGetValue(fileName, out var content))
        {
            return Task.FromResult<StoredEmbed?>(null);
        }

        Stream stream = new MemoryStream(content);
        return Task.FromResult<StoredEmbed?>(new StoredEmbed(stream, fileName));
    }

    public Task DeleteAsync(string fileName, CancellationToken cancellationToken)
    {
        this.embeds.TryRemove(fileName, out _);
        return Task.CompletedTask;
    }

    public void Reset() => this.embeds.Clear();
}
