namespace Application.Abstractions;

public interface IPhotoStorage
{
    Task<string> SaveAsync(PhotoContent photo, CancellationToken cancellationToken);

    Task<StoredPhoto?> OpenAsync(string fileName, CancellationToken cancellationToken);

    /// <summary>
    /// A resized copy of the photo for grid/list display, generated on first request and cached
    /// alongside the original thereafter. Falls back to the full-resolution original if the
    /// photo can't be decoded as an image (e.g. a legacy non-image upload).
    /// </summary>
    Task<StoredPhoto?> OpenThumbnailAsync(string fileName, CancellationToken cancellationToken);

    /// <summary>
    /// Removes the photo and its cached thumbnail. A file that does not exist is not an error, but
    /// a file that exists and cannot be removed throws: it may still be served, so callers must
    /// decide explicitly what to do (keep the photo hidden, or log and move on).
    /// </summary>
    Task DeleteAsync(string fileName, CancellationToken cancellationToken);
}
