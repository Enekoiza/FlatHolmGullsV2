namespace Api.IntegrationTests.Tests;

using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Admin;
using Shouldly;
using Xunit;

public sealed class AdminOverviewTests : IntegrationTestBase
{
    public AdminOverviewTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Overview_counts_only_sightings_within_the_last_30_days_of_submission()
    {
        // Authenticate before moving the fake clock — the JWT is minted from the same clock,
        // so a token born in the past would already be expired by the real validation middleware.
        var client = await this.CreateAuthenticatedClientAsync();
        var now = this.Factory.Clock.UtcNow;

        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird());
            await db.SaveChangesAsync();

            // Inside the 30-day window.
            db.Spotlogs.Add(SeedData.Sighting("GJ1234", submissionTs: now.AddDays(-15)));
            // Exactly on the boundary (>=), still counted.
            db.Spotlogs.Add(SeedData.Sighting("GJ1234", submissionTs: now.AddDays(-30)));
            // Outside the 30-day window.
            db.Spotlogs.Add(SeedData.Sighting("GJ1234", submissionTs: now.AddDays(-45)));
        });

        var overview = await client.GetFromJsonAsync<AdminOverviewResponse>("/admin/overview");

        overview!.SightingsLast30Days.ShouldBe(2);
        overview.TotalSightings.ShouldBe(3);
        overview.RingedGulls.ShouldBe(1);
    }

    [Fact]
    public async Task Overview_recent_activity_carries_the_ring_identifiers_needed_to_navigate_to_the_bird()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var now = this.Factory.Clock.UtcNow;

        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ9999", colourRingCode: "A11", colourRingColour: "H"));
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting("GJ9999", submissionTs: now.AddDays(-10)));
        });

        var overview = await client.GetFromJsonAsync<AdminOverviewResponse>("/admin/overview");

        var recent = overview!.Recent.ShouldHaveSingleItem();
        recent.MetalRing.ShouldBe("GJ9999");
        recent.ColourRingCode.ShouldBe("A11");
    }
}
