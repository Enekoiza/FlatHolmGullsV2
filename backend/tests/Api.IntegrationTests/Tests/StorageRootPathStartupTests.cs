namespace Api.IntegrationTests.Tests;

using Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

/// <summary>
/// Exercises AddInfrastructure's eager PhotoStorage:RootPath / EmbedStorage:RootPath validation
/// directly. FlatHolmGullsWebAppFactory always supplies well-formed absolute paths for these
/// (see its constructor), so nothing else in the suite would catch a regression that removed
/// this validation — even though it's the exact check that would have caught the production
/// incident it exists for: an uploaded news embed silently disappearing on the next deploy
/// because EmbedStorage:RootPath was never set.
/// </summary>
public sealed class StorageRootPathStartupTests : IDisposable
{
    private readonly string validPhotoRootPath =
        Path.Combine(Path.GetTempPath(), "flatholmgulls-tests-photos-" + Guid.NewGuid().ToString("N"));

    private readonly string validEmbedRootPath =
        Path.Combine(Path.GetTempPath(), "flatholmgulls-tests-embeds-" + Guid.NewGuid().ToString("N"));

    private static IConfiguration BuildConfiguration(string? photoRootPath, string? embedRootPath)
    {
        var values = new Dictionary<string, string?>
        {
            ["PhotoStorage:RootPath"] = photoRootPath,
            ["EmbedStorage:RootPath"] = embedRootPath,
        };

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    [Fact]
    public void AddInfrastructure_throws_when_PhotoStorage_RootPath_is_missing()
    {
        var configuration = BuildConfiguration(photoRootPath: null, embedRootPath: this.validEmbedRootPath);

        Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddInfrastructure(configuration))
            .Message.ShouldContain("PhotoStorage:RootPath");
    }

    [Fact]
    public void AddInfrastructure_throws_when_EmbedStorage_RootPath_is_missing()
    {
        var configuration = BuildConfiguration(photoRootPath: this.validPhotoRootPath, embedRootPath: null);

        Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddInfrastructure(configuration))
            .Message.ShouldContain("EmbedStorage:RootPath");
    }

    [Fact]
    public void AddInfrastructure_throws_when_EmbedStorage_RootPath_is_inside_the_app_directory()
    {
        var configuration = BuildConfiguration(
            photoRootPath: this.validPhotoRootPath,
            embedRootPath: Path.Combine(AppContext.BaseDirectory, "embeds"));

        Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddInfrastructure(configuration))
            .Message.ShouldContain("release directory");
    }

    [Fact]
    public void AddInfrastructure_throws_when_PhotoStorage_RootPath_is_inside_the_app_directory()
    {
        var configuration = BuildConfiguration(
            photoRootPath: Path.Combine(AppContext.BaseDirectory, "photos"),
            embedRootPath: this.validEmbedRootPath);

        Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddInfrastructure(configuration))
            .Message.ShouldContain("release directory");
    }

    [Fact]
    public void AddInfrastructure_throws_when_PhotoStorage_RootPath_is_relative()
    {
        var configuration = BuildConfiguration(photoRootPath: "photos", embedRootPath: this.validEmbedRootPath);

        Should.Throw<InvalidOperationException>(() => new ServiceCollection().AddInfrastructure(configuration))
            .Message.ShouldContain("PhotoStorage:RootPath");
    }

    [Fact]
    public void AddInfrastructure_probes_writability_without_leaving_a_probe_file_behind()
    {
        var configuration = BuildConfiguration(photoRootPath: this.validPhotoRootPath, embedRootPath: this.validEmbedRootPath);

        // Both RootPaths are well-formed, so the eager storage validation succeeds and its
        // create-and-write-probe actually runs — AddInfrastructure itself still throws afterwards
        // (this in-memory configuration has no ConnectionStrings:FlatHolmGulls), which is
        // irrelevant to what this test checks: that the probe cleans up after itself.
        try
        {
            new ServiceCollection().AddInfrastructure(configuration);
        }
        catch (InvalidOperationException)
        {
        }

        Directory.GetFiles(this.validPhotoRootPath).ShouldBeEmpty();
        Directory.GetFiles(this.validEmbedRootPath).ShouldBeEmpty();
    }

    public void Dispose()
    {
        foreach (var path in new[] { this.validPhotoRootPath, this.validEmbedRootPath })
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
    }
}
