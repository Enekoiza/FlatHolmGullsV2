namespace Api.IntegrationTests.Fakes;

using System.Collections.Concurrent;
using Application.Abstractions;

/// <summary>Replaces disk-backed photo storage with an in-memory dictionary.</summary>
public sealed class InMemoryPhotoStorage : IPhotoStorage
{
    private readonly ConcurrentDictionary<string, PhotoContent> photos = new();
    private int callCount;

    /// <summary>1-based call number of SaveAsync that should throw, to simulate storage failing partway through a submission. Null (default) never fails.</summary>
    public int? FailOnCall { get; set; }

    /// <summary>Runs at the start of DeleteAsync, so a test can change data while a failed submission cleans up.</summary>
    public Func<Task>? BeforeDelete { get; set; }

    /// <summary>When true, DeleteAsync throws and keeps the file, to simulate a file that cannot be removed.</summary>
    public bool FailOnDelete { get; set; }

    /// <summary>Number of photos currently held.</summary>
    public int Count => this.photos.Count;

    public Task<string> SaveAsync(PhotoContent photo, CancellationToken cancellationToken)
    {
        var call = Interlocked.Increment(ref this.callCount);
        if (this.FailOnCall == call)
        {
            throw new IOException($"Simulated storage failure on call #{call}.");
        }

        var storedName = $"{Guid.NewGuid():N}_{photo.OriginalFileName}";
        this.photos[storedName] = photo;
        return Task.FromResult(storedName);
    }

    public Task<StoredPhoto?> OpenAsync(string fileName, CancellationToken cancellationToken)
    {
        if (!this.photos.TryGetValue(fileName, out var photo))
        {
            return Task.FromResult<StoredPhoto?>(null);
        }

        Stream stream = new MemoryStream(photo.Content);
        return Task.FromResult<StoredPhoto?>(new StoredPhoto(stream, photo.ContentType, photo.OriginalFileName));
    }

    // No real resizing here — actual thumbnail generation is exercised against the real
    // FileSystemPhotoStorage in FileSystemPhotoStorageTests, not through this in-memory fake.
    public Task<StoredPhoto?> OpenThumbnailAsync(string fileName, CancellationToken cancellationToken) =>
        this.OpenAsync(fileName, cancellationToken);

    public async Task DeleteAsync(string fileName, CancellationToken cancellationToken)
    {
        if (this.BeforeDelete is not null)
        {
            await this.BeforeDelete();
        }

        if (this.FailOnDelete)
        {
            throw new IOException("Simulated failure removing the photo file.");
        }

        this.photos.TryRemove(fileName, out _);
    }

    /// <summary>Resets all state between tests. FailOnCall is an absolute call number, so it is
    /// only meaningful when callCount also restarts at zero — resetting one without the other
    /// makes FailOnCall silently stop firing depending on run order.</summary>
    public void Reset()
    {
        this.photos.Clear();
        Interlocked.Exchange(ref this.callCount, 0);
        this.FailOnCall = null;
        this.BeforeDelete = null;
        this.FailOnDelete = false;
    }
}
