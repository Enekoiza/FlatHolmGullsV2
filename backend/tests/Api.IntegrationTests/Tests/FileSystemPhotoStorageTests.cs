namespace Api.IntegrationTests.Tests;

using System.Reflection;
using System.Runtime.Versioning;
using Application.Abstractions;
using Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;
using SkiaSharp;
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
    [SupportedOSPlatform("linux")]
    [SupportedOSPlatform("macos")]
    public async Task DeleteAsync_throws_when_the_photo_file_cannot_be_removed()
    {
        Assert.SkipWhen(
            OperatingSystem.IsWindows() || Environment.UserName == "root",
            "Needs POSIX directory permissions that are enforced for the current user.");

        var storage = new FileSystemPhotoStorage(
            Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemPhotoStorage>.Instance);
        var storedName = await storage.SaveAsync(
            new PhotoContent("bird.jpg", "image/jpeg", [0xFF, 0xD8, 0xFF]),
            CancellationToken.None);
        var original = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

        // A file cannot be unlinked from a directory the process may not write to.
        File.SetUnixFileMode(this.rootPath, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        try
        {
            await Should.ThrowAsync<IOException>(() => storage.DeleteAsync(storedName, CancellationToken.None));
            File.Exists(Path.Combine(this.rootPath, storedName)).ShouldBeTrue();
        }
        finally
        {
            File.SetUnixFileMode(this.rootPath, original);
        }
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
        using (var image = SKBitmap.Decode(thumbnail.Content))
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
        using var image = SKBitmap.Decode(thumbPath);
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
        // this test exercises OpenThumbnailAsync's own header check directly, not just a
        // cache hit against SaveAsync's marker.
        this.ResetThumbsCache();

        var result = await storage.OpenThumbnailAsync(storedName, CancellationToken.None);

        result.ShouldNotBeNull();
        result.FileName.ShouldBe(storedName);
        result.Content.Dispose();

        // Marked the same way as an undecodable file — dimensions never change, so this is just
        // as permanent a property of the photo, and a repeat request shouldn't re-read the header.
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

    [Theory]
    // Every EXIF orientation, with the corner of the upright thumbnail where the stored top-left
    // (red) quadrant has to end up.
    [InlineData(1, false, false)]
    [InlineData(2, true, false)]
    [InlineData(3, true, true)]
    [InlineData(4, false, true)]
    [InlineData(5, false, false)]
    [InlineData(6, true, false)]
    [InlineData(7, true, true)]
    [InlineData(8, false, true)]
    public async Task Thumbnail_applies_exif_orientation(int orientation, bool expectedRight, bool expectedBottom)
    {
        var source = WithExifOrientation(CreateCornerJpegBytes(width: 800, height: 400), (byte)orientation);

        using var thumbnail = await this.GenerateThumbnailAsync("corner.jpg", "image/jpeg", source);

        var swapsAxes = orientation >= 5;
        thumbnail.Width.ShouldBe(swapsAxes ? 250 : 500);
        thumbnail.Height.ShouldBe(swapsAxes ? 500 : 250);

        var x = expectedRight ? thumbnail.Width - 20 : 20;
        var y = expectedBottom ? thumbnail.Height - 20 : 20;
        thumbnail.GetPixel(x, y).Red.ShouldBeGreaterThan((byte)200);
        thumbnail.GetPixel(x, y).Blue.ShouldBeLessThan((byte)60);
    }

    [Fact]
    public async Task Thumbnail_flattens_transparency_onto_white()
    {
        var source = CreateImageBytes(600, 600, SKColors.Transparent, SKEncodedImageFormat.Png);

        using var thumbnail = await this.GenerateThumbnailAsync("clear.png", "image/png", source);

        var pixel = thumbnail.GetPixel(250, 250);
        pixel.Red.ShouldBeGreaterThan((byte)250);
        pixel.Green.ShouldBeGreaterThan((byte)250);
        pixel.Blue.ShouldBeGreaterThan((byte)250);
    }

    [Fact]
    public async Task Thumbnail_carries_no_exif()
    {
        var source = WithExifOrientation(CreateCornerJpegBytes(width: 800, height: 400), orientation: 1);
        source.AsSpan().IndexOf("Exif"u8).ShouldBeGreaterThan(0);

        await this.CreateStorage().SaveAsync(
            new PhotoContent("tagged.jpg", "image/jpeg", source), CancellationToken.None);

        var thumbPath = Directory.GetFiles(Path.Combine(this.rootPath, "thumbs"), "*.jpg").ShouldHaveSingleItem();
        var bytes = await File.ReadAllBytesAsync(thumbPath);
        bytes.AsSpan().IndexOf("Exif"u8).ShouldBe(-1);
    }

    [Theory]
    [InlineData("bird.png", "image/png", SKEncodedImageFormat.Png)]
    [InlineData("bird.webp", "image/webp", SKEncodedImageFormat.Webp)]
    public async Task Thumbnail_is_a_jpeg_for_png_and_webp_sources(string name, string contentType, SKEncodedImageFormat format)
    {
        var storage = this.CreateStorage();
        var storedName = await storage.SaveAsync(
            new PhotoContent(name, contentType, CreateImageBytes(900, 600, SKColors.Green, format)),
            CancellationToken.None);
        this.ResetThumbsCache();

        var thumbnail = await storage.OpenThumbnailAsync(storedName, CancellationToken.None);

        thumbnail.ShouldNotBeNull();
        thumbnail.ContentType.ShouldBe("image/jpeg");
        using (thumbnail.Content)
        {
            using var codec = SKCodec.Create(thumbnail.Content);
            codec.EncodedFormat.ShouldBe(SKEncodedImageFormat.Jpeg);
            codec.Info.Width.ShouldBe(500);
            codec.Info.Height.ShouldBe(333);
        }
    }

    [Fact]
    public async Task Thumbnail_keeps_aspect_ratio_within_500px()
    {
        var source = CreateImageBytes(600, 1200, SKColors.Green, SKEncodedImageFormat.Jpeg);

        using var thumbnail = await this.GenerateThumbnailAsync("tall.jpg", "image/jpeg", source);

        thumbnail.Width.ShouldBe(250);
        thumbnail.Height.ShouldBe(500);
    }

    [Fact]
    public async Task Thumbnail_of_a_small_photo_keeps_current_sizing()
    {
        var source = CreateImageBytes(200, 100, SKColors.Green, SKEncodedImageFormat.Jpeg);

        using var thumbnail = await this.GenerateThumbnailAsync("small.jpg", "image/jpeg", source);

        thumbnail.Width.ShouldBe(500);
        thumbnail.Height.ShouldBe(250);
    }

    [Fact]
    public async Task Truncated_jpeg_keeps_current_fallback()
    {
        var full = CreateCornerJpegBytes(width: 800, height: 400);

        using var thumbnail = await this.GenerateThumbnailAsync("cut.jpg", "image/jpeg", full[..(full.Length / 2)]);

        thumbnail.Width.ShouldBe(500);
        thumbnail.Height.ShouldBe(250);
    }

    [Fact]
    public async Task Thumbnail_is_not_generated_for_unsupported_formats()
    {
        var gif = Convert.FromBase64String("R0lGODlhAQABAIAAAP///wAAACH5BAEAAAAALAAAAAABAAEAAAICRAEAOw==");

        await this.CreateStorage().SaveAsync(
            new PhotoContent("disguised.jpg", "image/jpeg", gif), CancellationToken.None);

        var markerPath = Directory.GetFiles(Path.Combine(this.rootPath, "thumbs")).ShouldHaveSingleItem();
        Path.GetExtension(markerPath).ShouldBe(".nothumb");
    }

    [Fact]
    public async Task Thumbnail_is_refused_when_the_decode_buffer_would_exceed_256MB()
    {
        // Under the pixel budget, but 8200 x 8200 x 4 bytes is just over 256MB, and a PNG cannot
        // be decoded at a reduced scale.
        var source = CreateImageBytes(8200, 8200, SKColors.White, SKEncodedImageFormat.Png, SKColorType.Gray8);

        await this.CreateStorage().SaveAsync(
            new PhotoContent("large.png", "image/png", source), CancellationToken.None);

        var markerPath = Directory.GetFiles(Path.Combine(this.rootPath, "thumbs")).ShouldHaveSingleItem();
        Path.GetExtension(markerPath).ShouldBe(".nothumb");
    }

    [Fact]
    public async Task Thumbnail_cache_name_keeps_the_v1_500_78_tag()
    {
        await this.CreateStorage().SaveAsync(
            new PhotoContent("bird.jpg", "image/jpeg", CreateJpegBytes(1200, 800)), CancellationToken.None);

        var thumbPath = Directory.GetFiles(Path.Combine(this.rootPath, "thumbs")).ShouldHaveSingleItem();
        Path.GetFileName(thumbPath).ShouldEndWith(".v1-500-78.jpg");
    }

    [Fact]
    public void Encode_returns_null_instead_of_throwing_when_the_bitmap_has_no_pixels()
    {
        var method = typeof(FileSystemPhotoStorage).Assembly
            .GetType("Infrastructure.Storage.SkiaThumbnailRenderer")!
            .GetMethod("Encode", BindingFlags.NonPublic | BindingFlags.Static)!;
        // Never allocated, so there are no pixels to peek at.
        using var empty = new SKBitmap();

        var result = Should.NotThrow(
            () => method.Invoke(null, [empty, new SKSizeI(800, 400), SKEncodedOrigin.TopLeft]));

        result.ShouldBeNull();
    }

    [Fact]
    public void Infrastructure_does_not_reference_ImageSharp()
    {
        typeof(FileSystemPhotoStorage).Assembly.GetReferencedAssemblies()
            .Select(a => a.Name)
            .ShouldNotContain("SixLabors.ImageSharp");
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

    private FileSystemPhotoStorage CreateStorage() => new(
        Options.Create(new PhotoStorageOptions { RootPath = this.rootPath }),
        NullLogger<FileSystemPhotoStorage>.Instance);

    /// <summary>Stores <paramref name="content"/> and returns its thumbnail, generated from a cold cache.</summary>
    private async Task<SKBitmap> GenerateThumbnailAsync(string name, string contentType, byte[] content)
    {
        var storage = this.CreateStorage();
        var storedName = await storage.SaveAsync(new PhotoContent(name, contentType, content), CancellationToken.None);
        this.ResetThumbsCache();

        var thumbnail = await storage.OpenThumbnailAsync(storedName, CancellationToken.None);
        thumbnail.ShouldNotBeNull();
        using (thumbnail.Content)
        {
            // The original coming back instead would mean no thumbnail was generated.
            thumbnail.FileName.ShouldNotBe(storedName);
            return SKBitmap.Decode(thumbnail.Content);
        }
    }

    private static byte[] CreateJpegBytes(int width, int height) =>
        CreateImageBytes(width, height, SKColors.Black, SKEncodedImageFormat.Jpeg, SKColorType.Gray8);

    private static byte[] CreateImageBytes(
        int width, int height, SKColor colour, SKEncodedImageFormat format, SKColorType colourType = SKColorType.Rgba8888)
    {
        var alphaType = colourType == SKColorType.Gray8 ? SKAlphaType.Opaque : SKAlphaType.Premul;
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, colourType, alphaType));
        bitmap.Erase(colour);
        using var data = bitmap.Encode(format, 90);
        return data.ToArray();
    }

    /// <summary>A blue JPEG with a red top-left quadrant.</summary>
    private static byte[] CreateCornerJpegBytes(int width, int height)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Blue);
            using var paint = new SKPaint { Color = SKColors.Red };
            canvas.DrawRect(new SKRect(0, 0, width / 2f, height / 2f), paint);
        }

        using var data = bitmap.Encode(SKEncodedImageFormat.Jpeg, 90);
        return data.ToArray();
    }

    /// <summary>Inserts a minimal EXIF APP1 segment, holding only the orientation tag, after the JPEG start marker.</summary>
    private static byte[] WithExifOrientation(byte[] jpeg, byte orientation)
    {
        byte[] segment =
        [
            0xFF, 0xE1, 0x00, 0x22,
            (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0x00, 0x00,
            (byte)'M', (byte)'M', 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08,
            0x00, 0x01,
            0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01, 0x00, orientation, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00,
        ];
        return [.. jpeg[..2], .. segment, .. jpeg[2..]];
    }

    public void Dispose()
    {
        if (Directory.Exists(this.rootPath))
        {
            Directory.Delete(this.rootPath, recursive: true);
        }
    }
}
