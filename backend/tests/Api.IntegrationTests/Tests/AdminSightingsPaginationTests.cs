namespace Api.IntegrationTests.Tests;

using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Admin;
using Shouldly;
using Xunit;

/// <summary>
/// Every sighting submitted for the same calendar date shares an identical Ts (midnight), so
/// ties are the norm rather than the exception. Without a unique tiebreaker on the ORDER BY,
/// paging through tied rows with Skip/Take is not guaranteed stable across queries — a row can
/// repeat on a later page or be skipped entirely.
/// </summary>
public sealed class AdminSightingsPaginationTests : IntegrationTestBase
{
    public AdminSightingsPaginationTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Paging_through_sightings_with_identical_timestamps_returns_every_row_exactly_once()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var sameDay = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);

        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird());
            await db.SaveChangesAsync();

            for (var i = 0; i < 10; i++)
            {
                db.Spotlogs.Add(SeedData.Sighting("GJ1234", ts: sameDay, submissionTs: sameDay));
            }
        });

        var seenSpotIds = new HashSet<int>();
        for (var page = 1; page <= 5; page++)
        {
            var result = await client.GetFromJsonAsync<SightingsPageDto>($"/admin/sightings?page={page}&pageSize=2");
            result!.Items.Count.ShouldBe(2);
            foreach (var item in result.Items)
            {
                seenSpotIds.Add(item.SpotId).ShouldBeTrue($"SpotId {item.SpotId} was returned on more than one page.");
            }
        }

        seenSpotIds.Count.ShouldBe(10);
    }
}
