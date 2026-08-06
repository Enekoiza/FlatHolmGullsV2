namespace Api.IntegrationTests.Tests;

using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Admin;
using Domain.Entities;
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

    [Fact]
    public async Task Overview_excludes_a_null_submission_timestamp_from_the_30_day_count_without_erroring()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var now = this.Factory.Clock.UtcNow;

        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJNULLSUB"));
            await db.SaveChangesAsync();

            db.Spotlogs.Add(SeedData.Sighting("GJNULLSUB", submissionTs: now.AddDays(-5)));

            // spotlog is a pre-existing table (see backend/README.md "Prerequisites") whose real
            // schema allows NULL SubmissionTs on legacy rows — must not be countable as "within
            // the last 30 days" (we don't know when it was submitted) and must not crash the
            // aggregate query that used to assume a non-nullable DateTime.
            db.Spotlogs.Add(new Spotlog
            {
                Ts = now.AddDays(-5),
                SubmissionTs = null,
                Latitude = 51.38m,
                Longitude = -3.13m,
                IsAlive = true,
                MetalRing = "GJNULLSUB",
                PlaceName = "Flat Holm",
            });
        });

        var overview = await client.GetFromJsonAsync<AdminOverviewResponse>("/admin/overview");

        overview!.TotalSightings.ShouldBe(2);
        overview.SightingsLast30Days.ShouldBe(1);
    }
}
