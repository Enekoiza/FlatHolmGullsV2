namespace Api.IntegrationTests.Tests;

using Api.IntegrationTests.Harness;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

/// <summary>
/// GET /photos/{name} and /photos/thumb/{name} look a photo up by PhotoName on every request
/// (IsHiddenAsync), so the column needs an index.
/// </summary>
public sealed class PhotoIndexTests : IntegrationTestBase
{
    public PhotoIndexTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task The_photo_table_has_an_index_on_PhotoName()
    {
        using var scope = this.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();

        var count = await db.Database
            .SqlQueryRaw<int>(
                "SELECT COUNT(1) AS Value FROM INFORMATION_SCHEMA.STATISTICS WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = 'photo' AND INDEX_NAME = 'IX_Photo_PhotoName' AND COLUMN_NAME = 'PhotoName'")
            .SingleAsync();

        count.ShouldBe(1);
    }

    [Fact]
    public void The_model_declares_the_PhotoName_index()
    {
        using var scope = this.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();

        var index = db.Model.FindEntityType(typeof(Photo))!.GetIndexes()
            .SingleOrDefault(i => i.GetDatabaseName() == "IX_Photo_PhotoName");

        index.ShouldNotBeNull();
        index.Properties.Select(p => p.Name).ShouldBe([nameof(Photo.PhotoName)]);
    }
}
