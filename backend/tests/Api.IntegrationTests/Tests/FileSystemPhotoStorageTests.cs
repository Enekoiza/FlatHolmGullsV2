namespace Api.IntegrationTests.Tests;

using System.Reflection;
using Application.Abstractions;
using Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Memory;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

/// <summary>
/// Photos are written to durable storage before the spotlog is saved to the database. If the
/// database write then fails, the caller must be able to delete what was already written —
/// otherwise every retry after a transient DB failure leaves another orphaned file behind.
/// </summary>
public sealed class FileSystemPhotoStorageTests : IDisposable
{
    private readonly string rootPath = Path.Combine(Path.GetTempPath(), "flatholmgulls-tests-" + Guid.NewGuid().ToString("N"));

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("photos")]
    // Kept in sync with appsettings.json's PhotoStorage:RootPath placeholder — not just another
    // relative path, but specifically the value production would silently inherit if the real
    // env var were ever missing.
    [InlineData("<absolute-path-to-photo-storage>")]
    public void Constructor_rejects_a_root_path_that_is_not_absolute(string badRootPath)
    {
        Should.Throw<InvalidOperationException>(() => new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = badRootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance));
    }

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

    [Fact]
    public async Task OpenAsync_returns_null_for_the_thumbnail_directory_instead_of_throwing()
    {
        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);

        // The constructor always creates <root>/thumbs — opening it (e.g. an anonymous
        // GET /photos/thumbs) throws UnauthorizedAccessException on both Windows and Linux
        // without the catch this test guards.
        var result = await storage.OpenAsync("thumbs", CancellationToken.None);

        result.ShouldBeNull();
    }

    [Fact]
    public async Task OpenThumbnailAsync_generates_a_resized_copy_and_caches_it_on_disk()
    {
        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);

        var storedName = await storage.SaveAsync(
            new PhotoContent("bird.jpg", "image/jpeg", CreateJpegBytes(width: 1200, height: 800)),
            CancellationToken.None);

        // SaveAsync already generated a thumbnail eagerly — reset to a cold cache so this
        // actually exercises OpenThumbnailAsync's own generation path, not just a cache hit.
        this.ResetThumbsCache();

        var thumbnail = await storage.OpenThumbnailAsync(storedName, CancellationToken.None);

        thumbnail.ShouldNotBeNull();
        thumbnail.ContentType.ShouldBe("image/jpeg");
        using (var image = await Image.LoadAsync(thumbnail.Content, CancellationToken.None))
        {
            // 1200x800 downscaled to fit within 500x500 keeps the 3:2 aspect ratio.
            image.Width.ShouldBe(500);
            image.Height.ShouldBe(333);
        }

        thumbnail.Content.Dispose();

        var thumbPath = Directory.GetFiles(Path.Combine(this.rootPath, "thumbs")).ShouldHaveSingleItem();
        File.Exists(thumbPath).ShouldBeTrue();
    }

    [Fact]
    public async Task SaveAsync_eagerly_generates_the_thumbnail_so_the_first_request_never_has_to()
    {
        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);

        await storage.SaveAsync(
            new PhotoContent("bird.jpg", "image/jpeg", CreateJpegBytes(width: 1200, height: 800)),
            CancellationToken.None);

        // No OpenThumbnailAsync call at all — the thumbnail must already be sitting on disk from
        // SaveAsync itself, generated from the bytes already in memory rather than re-reading them
        // back off disk on first request.
        var thumbPath = Directory.GetFiles(Path.Combine(this.rootPath, "thumbs")).ShouldHaveSingleItem();
        using var image = await Image.LoadAsync(thumbPath, CancellationToken.None);
        image.Width.ShouldBe(500);
        image.Height.ShouldBe(333);
    }

    [Fact]
    public async Task OpenThumbnailAsync_falls_back_to_the_original_and_marks_a_photo_whose_pixel_count_exceeds_the_decodable_budget()
    {
        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);

        // Just over the pixel budget — small and highly compressible (solid colour), but decodes
        // into a large enough buffer to prove the identify-before-decode guard actually runs
        // before any such buffer is allocated, without needing a multi-gigabyte fixture to do it.
        var storedName = await storage.SaveAsync(
            new PhotoContent("huge.jpg", "image/jpeg", CreateJpegBytes(width: 10100, height: 10050)),
            CancellationToken.None);

        // SaveAsync's own eager attempt already hit the budget and wrote the marker — reset so
        // this test exercises OpenThumbnailAsync's Image.IdentifyAsync call directly, not just a
        // cache hit against SaveAsync's marker.
        this.ResetThumbsCache();

        var result = await storage.OpenThumbnailAsync(storedName, CancellationToken.None);

        result.ShouldNotBeNull();
        result.FileName.ShouldBe(storedName);
        result.Content.Dispose();

        // Marked the same way as an undecodable file — dimensions never change, so this is just
        // as permanent a property of the photo, and a repeat request shouldn't re-run Identify.
        var markerPath = Directory.GetFiles(Path.Combine(this.rootPath, "thumbs")).ShouldHaveSingleItem();
        Path.GetExtension(markerPath).ShouldBe(".nothumb");
    }

    [Fact]
    public async Task OpenThumbnailAsync_for_a_photo_deleted_directly_from_disk_returns_null_without_creating_a_thumbnail()
    {
        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);

        var storedName = await storage.SaveAsync(
            new PhotoContent("bird.jpg", "image/jpeg", CreateJpegBytes(width: 400, height: 300)),
            CancellationToken.None);

        // Bypasses storage.DeleteAsync entirely — simulates the original vanishing (e.g. a
        // concurrent admin delete) between requests, with no cached thumbnail surviving the loss.
        this.ResetThumbsCache();
        File.Delete(Path.Combine(this.rootPath, storedName));

        var result = await storage.OpenThumbnailAsync(storedName, CancellationToken.None);

        result.ShouldBeNull();
        Directory.GetFiles(Path.Combine(this.rootPath, "thumbs")).ShouldBeEmpty();
    }

    [Fact]
    public async Task OpenThumbnailAsync_reuses_the_cached_file_instead_of_regenerating_it()
    {
        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);

        var storedName = await storage.SaveAsync(
            new PhotoContent("bird.jpg", "image/jpeg", CreateJpegBytes(width: 800, height: 800)),
            CancellationToken.None);
        this.ResetThumbsCache();

        (await storage.OpenThumbnailAsync(storedName, CancellationToken.None))!.Content.Dispose();
        var thumbPath = Directory.GetFiles(Path.Combine(this.rootPath, "thumbs")).ShouldHaveSingleItem();
        var firstWriteTime = File.GetLastWriteTimeUtc(thumbPath);

        (await storage.OpenThumbnailAsync(storedName, CancellationToken.None))!.Content.Dispose();

        File.GetLastWriteTimeUtc(thumbPath).ShouldBe(firstWriteTime);
    }

    [Fact]
    public async Task OpenThumbnailAsync_falls_back_to_the_original_when_it_cannot_be_decoded_as_an_image()
    {
        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);

        var storedName = await storage.SaveAsync(
            new PhotoContent("not-really-an-image.jpg", "image/jpeg", [0x00, 0x01, 0x02, 0x03]),
            CancellationToken.None);
        this.ResetThumbsCache();

        var result = await storage.OpenThumbnailAsync(storedName, CancellationToken.None);

        result.ShouldNotBeNull();
        result.FileName.ShouldBe(storedName);
        result.Content.Dispose();

        // A negative marker is written instead of a thumbnail, so a repeat request for the same
        // undecodable photo doesn't re-attempt a full (unauthenticated, anonymous-endpoint) decode.
        var markerPath = Directory.GetFiles(Path.Combine(this.rootPath, "thumbs")).ShouldHaveSingleItem();
        Path.GetExtension(markerPath).ShouldBe(".nothumb");

        var secondResult = await storage.OpenThumbnailAsync(storedName, CancellationToken.None);
        secondResult.ShouldNotBeNull();
        secondResult.FileName.ShouldBe(storedName);
        secondResult.Content.Dispose();
    }

    [Fact]
    public async Task OpenThumbnailAsync_for_a_missing_file_returns_null_instead_of_throwing()
    {
        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);

        var result = await storage.OpenThumbnailAsync("never-existed.jpg", CancellationToken.None);

        result.ShouldBeNull();
    }

    [Fact]
    public async Task DeleteAsync_also_removes_the_cached_thumbnail()
    {
        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);

        var storedName = await storage.SaveAsync(
            new PhotoContent("bird.jpg", "image/jpeg", CreateJpegBytes(width: 800, height: 600)),
            CancellationToken.None);
        (await storage.OpenThumbnailAsync(storedName, CancellationToken.None))!.Content.Dispose();
        Directory.GetFiles(Path.Combine(this.rootPath, "thumbs")).ShouldHaveSingleItem();

        await storage.DeleteAsync(storedName, CancellationToken.None);

        Directory.GetFiles(Path.Combine(this.rootPath, "thumbs")).ShouldBeEmpty();
    }

    [Fact]
    public async Task DeleteAsync_also_removes_a_negative_marker_for_an_undecodable_photo()
    {
        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);

        var storedName = await storage.SaveAsync(
            new PhotoContent("not-really-an-image.jpg", "image/jpeg", [0x00, 0x01, 0x02, 0x03]),
            CancellationToken.None);
        (await storage.OpenThumbnailAsync(storedName, CancellationToken.None))!.Content.Dispose();
        Directory.GetFiles(Path.Combine(this.rootPath, "thumbs")).ShouldHaveSingleItem();

        await storage.DeleteAsync(storedName, CancellationToken.None);

        Directory.GetFiles(Path.Combine(this.rootPath, "thumbs")).ShouldBeEmpty();
    }

    [Fact]
    public async Task OpenThumbnailAsync_concurrent_first_requests_for_the_same_photo_generate_only_once()
    {
        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);

        var storedName = await storage.SaveAsync(
            new PhotoContent("bird.jpg", "image/jpeg", CreateJpegBytes(width: 1000, height: 1000)),
            CancellationToken.None);

        // SaveAsync itself already generated a thumbnail eagerly — reset to a cold cache so the
        // 20 concurrent requests below actually exercise the on-demand generation/dedup path
        // rather than all just opening the pre-warmed file.
        this.ResetThumbsCache();

        // Doesn't directly count decodes (that would need an injectable hook), but pins the
        // externally-observable contract: every concurrent caller gets a valid, complete
        // thumbnail and exactly one file ends up on disk, with no corruption or thrown exception
        // from N callers racing the same generate-then-rename sequence.
        var results = await Task.WhenAll(Enumerable.Range(0, 20)
            .Select(_ => storage.OpenThumbnailAsync(storedName, CancellationToken.None)));

        foreach (var result in results)
        {
            result.ShouldNotBeNull();
            result.ContentType.ShouldBe("image/jpeg");
            result.Content.Dispose();
        }

        Directory.GetFiles(Path.Combine(this.rootPath, "thumbs")).ShouldHaveSingleItem();
    }

    [Fact]
    public async Task TryGenerateThumbnailFromStreamAsync_does_not_resurrect_a_thumbnail_for_a_photo_deleted_mid_generation()
    {
        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);

        var storedName = await storage.SaveAsync(
            new PhotoContent("bird.jpg", "image/jpeg", CreateJpegBytes(width: 400, height: 300)),
            CancellationToken.None);
        this.ResetThumbsCache();

        // Drives the private generation method directly (via reflection) with a stream that
        // deletes the original the moment generation starts reading it — standing in for a
        // concurrent admin delete landing anywhere during decode/encode. Deterministically hits
        // the fast-path existence check right before File.Move (the post-Move re-check exists for
        // the narrower window after that point, which isn't reproducible without an injectable
        // delay); together the two checks mean no interleaving of a concurrent delete can
        // resurrect a thumbnail, and this proves the guard holds end-to-end for the reachable one.
        var thumbFullPath = typeof(FileSystemPhotoStorage)
            .GetMethod("ThumbnailFullPath", BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(storage, [storedName]) as string;
        var negativeMarkerPath = thumbFullPath + ".nothumb";
        var originalPath = Path.Combine(this.rootPath, storedName);
        var originalBytes = await File.ReadAllBytesAsync(originalPath);

        var method = typeof(FileSystemPhotoStorage).GetMethod(
            "TryGenerateThumbnailFromStreamAsync", BindingFlags.NonPublic | BindingFlags.Instance)!;
        using var deletingStream = new DeleteOnFirstReadStream(originalBytes, originalPath);
        var task = (Task<bool>)method.Invoke(storage, [deletingStream, storedName, thumbFullPath, negativeMarkerPath])!;
        var generated = await task;

        generated.ShouldBeFalse();
        File.Exists(thumbFullPath).ShouldBeFalse();
        File.Exists(negativeMarkerPath).ShouldBeFalse();
    }

    /// <summary>Deletes <paramref name="fileToDeleteOnFirstRead"/> the first time it's read from — stands in for a concurrent admin delete landing mid-decode.</summary>
    private sealed class DeleteOnFirstReadStream(byte[] content, string fileToDeleteOnFirstRead) : MemoryStream(content)
    {
        private bool deleted;

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (!this.deleted)
            {
                this.deleted = true;
                File.Delete(fileToDeleteOnFirstRead);
            }

            return base.Read(buffer, offset, count);
        }
    }

    private void ResetThumbsCache()
    {
        foreach (var cached in Directory.GetFiles(Path.Combine(this.rootPath, "thumbs")))
        {
            File.Delete(cached);
        }
    }

    // Deliberately not SixLabors.ImageSharp.Configuration.Default: that's the process-wide static
    // instance Infrastructure.DependencyInjection.AddInfrastructure mutates to a 256MB decode-buffer
    // limit, so building a >256MB fixture here (see the 10100x10050 case below) would fail whenever
    // this test happens to run in the same process *after* any WebApplicationFactory-backed test —
    // an order-dependent flake, not anything about the photo itself. A dedicated Configuration with
    // its own, generously-sized allocator keeps fixture construction independent of that shared state.
    private static readonly Configuration FixtureConfiguration = new()
    {
        MemoryAllocator = MemoryAllocator.Create(new MemoryAllocatorOptions { AllocationLimitMegabytes = 512 }),
    };

    private static byte[] CreateJpegBytes(int width, int height)
    {
        using var image = new Image<Rgba32>(FixtureConfiguration, width, height);
        using var stream = new MemoryStream();
        image.Save(stream, new JpegEncoder());
        return stream.ToArray();
    }

    public void Dispose()
    {
        if (Directory.Exists(this.rootPath))
        {
            Directory.Delete(this.rootPath, recursive: true);
        }
    }
}
