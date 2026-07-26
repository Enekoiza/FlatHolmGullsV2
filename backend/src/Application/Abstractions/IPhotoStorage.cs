namespace Application.Abstractions;

public interface IPhotoStorage
{
    Task<string> SaveAsync(PhotoContent photo, CancellationToken cancellationToken);

    Task<StoredPhoto?> OpenAsync(string fileName, CancellationToken cancellationToken);

    Task DeleteAsync(string fileName, CancellationToken cancellationToken);
}
