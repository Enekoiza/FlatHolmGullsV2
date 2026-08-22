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
    public async Task Lookup_by_metal_ring_returns_the_bird_with_its_sightings_but_never_echoes_the_ring_back()
    {
        var bird = SeedData.Bird(metalRing: "GJ1111");
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(bird);
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting("GJ1111"));
        });

        var client = this.CreateClient();

        var response = await client.GetFromJsonAsync<BirdLookupResponse>("/birds/lookup?metalRing=GJ1111");

        var record = response!.Birds.ShouldHaveSingleItem();
        // The metal ring stays valid to search BY (a legacy shared link), but the response must
        // never contain it — only the opaque public id.
        record.Bird.PublicId.ShouldBe(bird.PublicId);
        record.Sightings.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Lookup_by_public_id_returns_the_bird()
    {
        var bird = SeedData.Bird(metalRing: "GJPUB01");
        await this.SeedAsync(db => { db.Birds.Add(bird); return Task.CompletedTask; });

        var client = this.CreateClient();

        var response = await client.GetFromJsonAsync<BirdLookupResponse>($"/birds/lookup?publicId={bird.PublicId}");

        response!.Birds.ShouldHaveSingleItem().Bird.PublicId.ShouldBe(bird.PublicId);
    }

    [Fact]
    public async Task Lookup_by_colour_ring_code_returns_the_matching_bird()
    {
        var bird = SeedData.Bird(metalRing: "GJ2222", colourRingCode: "Z99");
        await this.SeedAsync(db => { db.Birds.Add(bird); return Task.CompletedTask; });

        var client = this.CreateClient();

        var response = await client.GetFromJsonAsync<BirdLookupResponse>("/birds/lookup?colourRingCode=Z99");

        response!.Birds.ShouldHaveSingleItem().Bird.PublicId.ShouldBe(bird.PublicId);
    }

    [Fact]
    public async Task Lookup_by_colour_ring_code_ignores_a_bird_with_no_recorded_colour_but_metal_ring_still_finds_it()
    {
        // Legacy data: a colour ring code with no ColourRingColour on record isn't identifiable
        // as a colour ring at all — it must not surface via colour ring search, only by its
        // metal ring.
        var bird = SeedData.Bird(metalRing: "GJ3333", colourRingCode: "Z88");
        bird.ColourRingColour = null;
        await this.SeedAsync(db => { db.Birds.Add(bird); return Task.CompletedTask; });

        var client = this.CreateClient();

        var byColour = await client.GetAsync("/birds/lookup?colourRingCode=Z88");
        byColour.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var byMetal = await client.GetFromJsonAsync<BirdLookupResponse>("/birds/lookup?metalRing=GJ3333");
        byMetal!.Birds.ShouldHaveSingleItem().Bird.PublicId.ShouldBe(bird.PublicId);
    }

    [Fact]
    public async Task Lookup_by_a_reused_colour_ring_returns_the_most_recently_ringed_bird_first()
    {
        var older = SeedData.Bird(
            metalRing: "GJOLD",
            colourRingCode: "R77",
            colourRingColour: "White",
            ts: new DateTime(2018, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var newer = SeedData.Bird(
            metalRing: "GJNEW",
            colourRingCode: "R77",
            colourRingColour: "White",
            ts: new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        await this.SeedAsync(db => { db.Birds.AddRange(older, newer); return Task.CompletedTask; });

        var client = this.CreateClient();

        var response = await client.GetFromJsonAsync<BirdLookupResponse>("/birds/lookup?colourRingCode=R77");

        response!.Birds.Count.ShouldBe(2);
        response.Birds[0].Bird.PublicId.ShouldBe(newer.PublicId);
    }

    [Fact]
    public async Task Lookup_by_a_reused_colour_ring_with_a_colour_returns_only_the_matching_bird()
    {
        // GJNEW (Green) is the more recently ringed of the two — without the colour, the
        // lookup would fall back to "most recently ringed" and return GJNEW instead of the
        // requested GJOLD (Red). This is the exact scenario reported as a bug: the statistics
        // chart's tooltip said "Red 1RF" but the link landed on the Green bird.
        var oldRed = SeedData.Bird(
            metalRing: "GJOLD",
            colourRingCode: "1RF",
            colourRingColour: "Red",
            ts: new DateTime(2010, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        var newGreen = SeedData.Bird(
            metalRing: "GJNEW",
            colourRingCode: "1RF",
            colourRingColour: "Green",
            ts: new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
        await this.SeedAsync(db => { db.Birds.AddRange(oldRed, newGreen); return Task.CompletedTask; });

        var client = this.CreateClient();

        var response = await client.GetFromJsonAsync<BirdLookupResponse>(
            "/birds/lookup?colourRingCode=1RF&colourRingColour=Red");

        response!.Birds.ShouldHaveSingleItem().Bird.PublicId.ShouldBe(oldRed.PublicId);
    }

    [Fact]
    public async Task Lookup_by_a_reused_colour_ring_with_tied_ringing_dates_returns_a_stable_order()
    {
        // Both birds share the exact same Ts (e.g. two legacy rows with the same, or no, real
        // ringing date) — without a secondary sort key, MySQL gives no ordering guarantee among
        // tied rows, so the same query could non-deterministically return a different bird
        // first across calls. MetalRing descending as the tiebreaker makes this deterministic.
        var tiedTs = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var tie1 = SeedData.Bird(metalRing: "GJTIE001", colourRingCode: "R88", colourRingColour: "White", ts: tiedTs);
        var tie2 = SeedData.Bird(metalRing: "GJTIE002", colourRingCode: "R88", colourRingColour: "White", ts: tiedTs);
        await this.SeedAsync(db => { db.Birds.AddRange(tie1, tie2); return Task.CompletedTask; });

        var client = this.CreateClient();

        var response = await client.GetFromJsonAsync<BirdLookupResponse>("/birds/lookup?colourRingCode=R88");

        response!.Birds.Count.ShouldBe(2);
        response.Birds[0].Bird.PublicId.ShouldBe(tie2.PublicId);
        response.Birds[1].Bird.PublicId.ShouldBe(tie1.PublicId);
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
