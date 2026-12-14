namespace Api.IntegrationTests.Tests;

using Api.Common;
using Microsoft.Extensions.Configuration;
using Shouldly;
using Xunit;

public sealed class DevelopmentStorageDefaultsTests : IDisposable
{
    private readonly string solutionRoot =
        Path.Combine(Path.GetTempPath(), "flatholmgulls-tests-solution-" + Guid.NewGuid().ToString("N"));

    private readonly string contentRoot;

    public DevelopmentStorageDefaultsTests()
    {
        this.contentRoot = Path.Combine(this.solutionRoot, "src", "Api");
        Directory.CreateDirectory(this.contentRoot);
        File.WriteAllText(Path.Combine(this.solutionRoot, "FlatHolmGulls.slnx"), "<Solution />");
    }

    private static ConfigurationManager BuildConfiguration(string? photoRootPath, string? embedRootPath)
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PhotoStorage:RootPath"] = photoRootPath,
            ["EmbedStorage:RootPath"] = embedRootPath,
        });

        return configuration;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("<absolute-path-to-photo-storage>")]
    [InlineData("photos")]
    public void Applies_default_when_the_configured_value_is_not_an_absolute_path(string? configured)
    {
        var configuration = BuildConfiguration(configured, configured);

        DevelopmentStorageDefaults.Apply(configuration, isDevelopment: true, this.contentRoot);

        configuration["PhotoStorage:RootPath"].ShouldBe(Path.Combine(this.solutionRoot, ".local-storage", "photos"));
        configuration["EmbedStorage:RootPath"].ShouldBe(Path.Combine(this.solutionRoot, ".local-storage", "embeds"));
    }

    [Fact]
    public void Keeps_a_configured_absolute_path()
    {
        var photos = Path.Combine(Path.GetTempPath(), "my-photos");
        var embeds = Path.Combine(Path.GetTempPath(), "my-embeds");
        var configuration = BuildConfiguration(photos, embeds);

        DevelopmentStorageDefaults.Apply(configuration, isDevelopment: true, this.contentRoot);

        configuration["PhotoStorage:RootPath"].ShouldBe(photos);
        configuration["EmbedStorage:RootPath"].ShouldBe(embeds);
    }

    [Fact]
    public void Replaces_only_the_value_that_is_not_absolute()
    {
        var photos = Path.Combine(Path.GetTempPath(), "my-photos");
        var configuration = BuildConfiguration(photos, "<absolute-path-to-embed-storage>");

        DevelopmentStorageDefaults.Apply(configuration, isDevelopment: true, this.contentRoot);

        configuration["PhotoStorage:RootPath"].ShouldBe(photos);
        configuration["EmbedStorage:RootPath"].ShouldBe(Path.Combine(this.solutionRoot, ".local-storage", "embeds"));
    }

    [Fact]
    public void Does_not_apply_outside_development()
    {
        var configuration = BuildConfiguration("<absolute-path-to-photo-storage>", null);

        DevelopmentStorageDefaults.Apply(configuration, isDevelopment: false, this.contentRoot);

        configuration["PhotoStorage:RootPath"].ShouldBe("<absolute-path-to-photo-storage>");
        configuration["EmbedStorage:RootPath"].ShouldBeNull();
    }

    [Fact]
    public void Leaves_configuration_untouched_when_the_solution_root_cannot_be_found()
    {
        var orphan = Path.Combine(Path.GetTempPath(), "flatholmgulls-tests-orphan-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(orphan);
        try
        {
            var configuration = BuildConfiguration(null, null);

            DevelopmentStorageDefaults.Apply(configuration, isDevelopment: true, orphan);

            configuration["PhotoStorage:RootPath"].ShouldBeNull();
            configuration["EmbedStorage:RootPath"].ShouldBeNull();
        }
        finally
        {
            Directory.Delete(orphan, recursive: true);
        }
    }

    [Fact]
    public void Returns_the_paths_it_applied()
    {
        var configuration = BuildConfiguration(null, null);

        var applied = DevelopmentStorageDefaults.Apply(configuration, isDevelopment: true, this.contentRoot);

        applied.Count.ShouldBe(2);
        applied["PhotoStorage:RootPath"].ShouldBe(Path.Combine(this.solutionRoot, ".local-storage", "photos"));
        applied["EmbedStorage:RootPath"].ShouldBe(Path.Combine(this.solutionRoot, ".local-storage", "embeds"));
    }

    [Fact]
    public void Returns_only_the_value_it_replaced()
    {
        var photos = Path.Combine(Path.GetTempPath(), "my-photos");
        var configuration = BuildConfiguration(photos, "<absolute-path-to-embed-storage>");

        var applied = DevelopmentStorageDefaults.Apply(configuration, isDevelopment: true, this.contentRoot);

        applied.Keys.ShouldBe(["EmbedStorage:RootPath"]);
        applied["EmbedStorage:RootPath"].ShouldBe(Path.Combine(this.solutionRoot, ".local-storage", "embeds"));
    }

    [Fact]
    public void Returns_nothing_when_both_paths_are_absolute()
    {
        var configuration = BuildConfiguration(
            Path.Combine(Path.GetTempPath(), "my-photos"),
            Path.Combine(Path.GetTempPath(), "my-embeds"));

        var applied = DevelopmentStorageDefaults.Apply(configuration, isDevelopment: true, this.contentRoot);

        applied.ShouldBeEmpty();
    }

    [Fact]
    public void Returns_nothing_outside_development()
    {
        var configuration = BuildConfiguration(null, null);

        var applied = DevelopmentStorageDefaults.Apply(configuration, isDevelopment: false, this.contentRoot);

        applied.ShouldBeEmpty();
    }

    [Fact]
    public void Returns_nothing_when_the_solution_root_cannot_be_found()
    {
        var orphan = Path.Combine(Path.GetTempPath(), "flatholmgulls-tests-orphan-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(orphan);
        try
        {
            var configuration = BuildConfiguration(null, null);

            var applied = DevelopmentStorageDefaults.Apply(configuration, isDevelopment: true, orphan);

            applied.ShouldBeEmpty();
        }
        finally
        {
            Directory.Delete(orphan, recursive: true);
        }
    }

    public void Dispose()
    {
        if (Directory.Exists(this.solutionRoot))
        {
            Directory.Delete(this.solutionRoot, recursive: true);
        }
    }
}
