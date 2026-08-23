namespace Api.IntegrationTests.Tests;

using Application.Abstractions;
using Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;
using Xunit;

/// <summary>
/// Exercises the real name-shape regex directly against <see cref="FileSystemEmbedStorage"/> —
/// the integration tests in NewsTests.cs go through InMemoryEmbedStorage instead, which doesn't
/// enforce this shape, so nothing else in the suite would catch a regression here.
/// </summary>
public sealed class FileSystemEmbedStorageTests : IDisposable
{
    private readonly string rootPath = Path.Combine(Path.GetTempPath(), "flatholmgulls-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task SaveAsync_then_OpenAsync_round_trips_the_content()
    {
        var storage = new FileSystemEmbedStorage(
            Options.Create(new EmbedStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemEmbedStorage>.Instance);

        var storedName = await storage.SaveAsync(new EmbedContent("<!doctype html><p>Map</p>"u8.ToArray()), CancellationToken.None);

        var result = await storage.OpenAsync(storedName, CancellationToken.None);

        result.ShouldNotBeNull();
        using var reader = new StreamReader(result.Content);
        (await reader.ReadToEndAsync()).ShouldBe("<!doctype html><p>Map</p>");
    }

    [Theory]
    [InlineData("not-the-right-shape.html")]
    [InlineData("20260101000000_deadbeefdeadbeefdeadbeefdeadbeef.htm")]
    [InlineData("20260101000000_TOOSHORT.html")]
    [InlineData("../../etc/passwd")]
    public async Task OpenAsync_rejects_a_name_that_does_not_match_what_SaveAsync_produces(string name)
    {
        var storage = new FileSystemEmbedStorage(
            Options.Create(new EmbedStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemEmbedStorage>.Instance);

        var result = await storage.OpenAsync(name, CancellationToken.None);

        result.ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("embeds")]
    // Kept in sync with appsettings.json's EmbedStorage:RootPath placeholder — not just another
    // relative path, but specifically the value production would silently inherit if the real
    // env var were ever missing.
    [InlineData("<absolute-path-to-embed-storage>")]
    public void Constructor_rejects_a_root_path_that_is_not_absolute(string rootPath)
    {
        Should.Throw<InvalidOperationException>(() => new FileSystemEmbedStorage(
            Options.Create(new EmbedStorageOptions { RootPath = rootPath }),
            NullLogger<FileSystemEmbedStorage>.Instance));
    }

    [Fact]
    public async Task OpenAsync_for_a_well_formed_but_never_uploaded_name_returns_null_instead_of_throwing()
    {
        var storage = new FileSystemEmbedStorage(
            Options.Create(new EmbedStorageOptions { RootPath = this.rootPath }),
            NullLogger<FileSystemEmbedStorage>.Instance);

        var result = await storage.OpenAsync("20260101000000_deadbeefdeadbeefdeadbeefdeadbeef.html", CancellationToken.None);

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
