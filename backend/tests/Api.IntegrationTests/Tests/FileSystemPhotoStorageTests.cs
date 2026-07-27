namespace Api.IntegrationTests.Tests;

using Application.Abstractions;
using Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

/// <summary>
/// Photos are written to durable storage before the spotlog is saved to the database. If the
/// database write then fails, the caller must be able to delete what was already written —
/// otherwise every retry after a transient DB failure leaves another orphaned file behind.
/// </summary>
public sealed class FileSystemPhotoStorageTests : IDisposable
{
    private readonly string rootPath = Path.Combine(Path.GetTempPath(), "flatholmgulls-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task DeleteAsync_removes_a_previously_saved_photo_from_disk()
    {
        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);

        var storedName = await storage.SaveAsync(
            new PhotoContent("bird.jpg", "image/jpeg", [0xFF, 0xD8, 0xFF]),
            CancellationToken.None);

        File.Exists(Path.Combine(this.rootPath, storedName)).ShouldBeTrue();

        await storage.DeleteAsync(storedName, CancellationToken.None);

        File.Exists(Path.Combine(this.rootPath, storedName)).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteAsync_on_a_file_that_does_not_exist_does_not_throw()
    {
        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);

        await Should.NotThrowAsync(() => storage.DeleteAsync("never-existed.jpg", CancellationToken.None));
    }

    [Fact]
    public async Task OpenAsync_for_a_missing_file_returns_null_instead_of_throwing()
    {
        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);

        var result = await storage.OpenAsync("never-existed.jpg", CancellationToken.None);

        result.ShouldBeNull();
    }

    public void Dispose()
    {
        if (Directory.Exists(this.rootPath))
        {
            Directory.Delete(this.rootPath, recursive: true);
        }
    }
}
