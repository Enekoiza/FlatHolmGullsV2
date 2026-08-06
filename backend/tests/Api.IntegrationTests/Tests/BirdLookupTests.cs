namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Birds.Lookup;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

public sealed class BirdLookupTests : IntegrationTestBase
{
    public BirdLookupTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Lookup_by_metal_ring_returns_the_bird_with_its_sightings()
    {
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ1111"));
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting("GJ1111"));
        });

        var client = this.CreateClient();

        var response = await client.GetFromJsonAsync<BirdLookupResponse>("/birds/lookup?metalRing=GJ1111");

        var record = response!.Birds.ShouldHaveSingleItem();
        record.Bird.MetalRing.ShouldBe("GJ1111");
        record.Sightings.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Lookup_by_colour_ring_code_returns_the_matching_bird()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ2222", colourRingCode: "Z99"));
            return Task.CompletedTask;
        });

        var client = this.CreateClient();

        var response = await client.GetFromJsonAsync<BirdLookupResponse>("/birds/lookup?colourRingCode=Z99");

        response!.Birds.ShouldHaveSingleItem().Bird.MetalRing.ShouldBe("GJ2222");
    }

    [Fact]
    public async Task Lookup_by_a_reused_colour_ring_returns_the_most_recently_ringed_bird_first()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(
                metalRing: "GJOLD",
                colourRingCode: "R77",
                colourRingColour: "White",
                ts: new DateTime(2018, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            db.Birds.Add(SeedData.Bird(
                metalRing: "GJNEW",
                colourRingCode: "R77",
                colourRingColour: "White",
                ts: new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            return Task.CompletedTask;
        });

        var client = this.CreateClient();

        var response = await client.GetFromJsonAsync<BirdLookupResponse>("/birds/lookup?colourRingCode=R77");

        response!.Birds.Count.ShouldBe(2);
        response.Birds[0].Bird.MetalRing.ShouldBe("GJNEW");
    }

    [Fact]
    public async Task Lookup_for_a_bird_with_a_legacy_zero_date_sighting_returns_200_with_an_unknown_date()
    {
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJZERO"));
            await db.SaveChangesAsync();

            // Legacy rows from before this app existed can carry MySQL's "0000-00-00" zero
            // date. The schema's Ts column is NOT NULL, so sql_mode has to be relaxed for this
            // one INSERT to even land — mirroring how such rows got in originally, long before
            // ConvertZeroDateTime was forced on the app's connection.
            await db.Database.ExecuteSqlRawAsync(
                "SET SESSION sql_mode=''; " +
                "INSERT INTO spotlog (Ts, SubmissionTs, Longitude, Latitude, IsAlive, MetalRing, PlaceName) " +
                "VALUES ('0000-00-00 00:00:00', '0000-00-00 00:00:00', -3.13, 51.38, 1, 'GJZERO', 'Flat Holm');");
        });

        var client = this.CreateClient();

        var response = await client.GetAsync("/birds/lookup?metalRing=GJZERO");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<BirdLookupResponse>();
        var record = body!.Birds.ShouldHaveSingleItem();
        record.Sightings.ShouldHaveSingleItem().SightedDateDisplay.ShouldBe("—");
    }

    [Fact]
    public async Task Lookup_for_a_bird_with_a_null_submission_timestamp_returns_200()
    {
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJNULLST"));
            await db.SaveChangesAsync();

            // spotlog is a pre-existing table (see backend/README.md "Prerequisites") whose real
            // schema allows NULL SubmissionTs on legacy rows — this is a genuine SQL NULL, not
            // MySQL's "0000-00-00" zero date (covered by the test above).
            db.Spotlogs.Add(new Spotlog
            {
                Ts = new DateTime(2024, 5, 17, 0, 0, 0, DateTimeKind.Utc),
                SubmissionTs = null,
                Latitude = 51.38m,
                Longitude = -3.13m,
                IsAlive = true,
                MetalRing = "GJNULLST",
                PlaceName = "Flat Holm",
            });
        });

        var client = this.CreateClient();

        var response = await client.GetAsync("/birds/lookup?metalRing=GJNULLST");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<BirdLookupResponse>();
        var record = body!.Birds.ShouldHaveSingleItem();
        record.Sightings.ShouldHaveSingleItem().SightedDateDisplay.ShouldBe("17/05/2024");
    }

    [Fact]
    public async Task Lookup_for_an_unknown_ring_returns_404()
    {
        var client = this.CreateClient();

        var response = await client.GetAsync("/birds/lookup?metalRing=DOES-NOT-EXIST");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
