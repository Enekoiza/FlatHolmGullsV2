namespace Application.Abstractions;

public interface IEmbedStorage
{
    Task<string> SaveAsync(EmbedContent embed, CancellationToken cancellationToken);

    Task<StoredEmbed?> OpenAsync(string fileName, CancellationToken cancellationToken);

    Task DeleteAsync(string fileName, CancellationToken cancellationToken);
}
