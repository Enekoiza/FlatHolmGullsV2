namespace Api.IntegrationTests.Tests;

using Api.IntegrationTests.Harness;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MySqlConnector;
using Shouldly;
using Xunit;

/// <summary>
/// Re-runs 0027_photo_moderation.sql against a database whose columns already exist, as happens
/// when an earlier run stopped part-way: the back-fill must follow the data, not the ALTER.
/// </summary>
public sealed class PhotoModerationMigrationTests : IntegrationTestBase
{
    public PhotoModerationMigrationTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Rerunning_after_the_columns_were_added_backfills_when_no_photo_has_moderation_state()
    {
        await this.SeedAsync(db =>
        {
            db.Photos.Add(new Photo { PhotoName = "a.jpg", ReviewedAt = null });
            db.Photos.Add(new Photo { PhotoName = "b.jpg", ReviewedAt = null });
            return Task.CompletedTask;
        });

        await this.RunScriptAsync();

        var photos = await this.LoadAllAsync();
        photos.Count.ShouldBe(2);
        photos.ShouldAllBe(p => p.ReviewedAt != null);
    }

    [Theory]
    [InlineData("reviewed")]
    [InlineData("hidden")]
    [InlineData("reported")]
    public async Task Rerunning_once_moderation_is_in_use_leaves_every_photo_as_it_was(string marker)
    {
        var reviewed = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        var markerPhoto = marker switch
        {
            "reviewed" => new Photo { PhotoName = "marker.jpg", ReviewedAt = reviewed },
            "hidden" => new Photo { PhotoName = "marker.jpg", IsHidden = true },
            _ => new Photo { PhotoName = "marker.jpg", ReportCount = 1, LastReportedAt = reviewed },
        };
        await this.SeedAsync(db =>
        {
            db.Photos.Add(markerPhoto);
            db.Photos.Add(new Photo { PhotoName = "new.jpg", ReviewedAt = null });
            return Task.CompletedTask;
        });

        await this.RunScriptAsync();

        var photos = await this.LoadAllAsync();
        photos.Single(p => p.PhotoName == "new.jpg").ReviewedAt.ShouldBeNull();
        photos.Single(p => p.PhotoName == "marker.jpg").ReviewedAt.ShouldBe(marker == "reviewed" ? reviewed : null);
    }

    private async Task RunScriptAsync()
    {
        var assembly = typeof(DbMigrator.MigrationScripts).Assembly;
        var resource = assembly.GetManifestResourceNames().Single(n => n.EndsWith("0027_photo_moderation.sql", StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!);
        var sql = await reader.ReadToEndAsync();

        var builder = new MySqlConnectionStringBuilder(this.Factory.ConnectionString) { AllowUserVariables = true };
        await using var connection = new MySqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
        await using var command = new MySqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private async Task<List<Photo>> LoadAllAsync()
    {
        using var scope = this.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        return await db.Photos.AsNoTracking().ToListAsync();
    }
}
