namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Statistics;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

public sealed class StatisticsTests : IntegrationTestBase
{
    public StatisticsTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Statistics_is_public()
    {
        var client = this.CreateClient();

        var response = await client.GetAsync("/statistics");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Sightings_are_grouped_by_year()
    {
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird());
            await db.SaveChangesAsync();

            db.Spotlogs.Add(SeedData.Sighting("GJ1234", ts: new DateTime(2024, 3, 1, 0, 0, 0, DateTimeKind.Utc)));
            db.Spotlogs.Add(SeedData.Sighting("GJ1234", ts: new DateTime(2024, 11, 1, 0, 0, 0, DateTimeKind.Utc)));
            db.Spotlogs.Add(SeedData.Sighting("GJ1234", ts: new DateTime(2025, 5, 1, 0, 0, 0, DateTimeKind.Utc)));
        });

        var client = this.CreateClient();
        var stats = await client.GetFromJsonAsync<StatisticsResponse>("/statistics");

        stats!.SightingsByYear.ShouldContain(y => y.Year == 2024 && y.Sightings == 2);
        stats.SightingsByYear.ShouldContain(y => y.Year == 2025 && y.Sightings == 1);

        // Ordered ascending by year, not by count.
        var years = stats.SightingsByYear.Select(y => y.Year).ToList();
        years.ShouldBe(years.OrderBy(y => y).ToList());
    }

    [Fact]
    public async Task Sightings_by_year_excludes_the_legacy_zero_date_sentinel()
    {
        // The real legacy sentinel is the literal MySQL "0000-00-00" datetime, which is only
        // converted to DateTime.MinValue when EF *materializes* a row — a Where clause is
        // translated to SQL and evaluated against the raw '0000-00-00' value, so seeding via EF
        // (which would store '0001-01-01') would not actually exercise the filter this test is
        // meant to prove. Insert the true sentinel with raw SQL instead, mirroring
        // BirdLookupTests.Lookup_for_a_bird_with_a_legacy_zero_date_sighting_returns_200_with_an_unknown_date.
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird());
            await db.SaveChangesAsync();

            db.Spotlogs.Add(SeedData.Sighting("GJ1234", ts: new DateTime(2024, 3, 1, 0, 0, 0, DateTimeKind.Utc)));
            await db.SaveChangesAsync();

            await db.Database.ExecuteSqlRawAsync(
                "SET SESSION sql_mode=''; " +
                "INSERT INTO spotlog (Ts, SubmissionTs, Longitude, Latitude, IsAlive, MetalRing, PlaceName) " +
                "VALUES ('0000-00-00 00:00:00', '0000-00-00 00:00:00', -3.13, 51.38, 1, 'GJ1234', 'Flat Holm');");
        });

        var client = this.CreateClient();
        var stats = await client.GetFromJsonAsync<StatisticsResponse>("/statistics");

        stats!.SightingsByYear.ShouldNotContain(y => y.Year <= 1);
        stats.SightingsByYear.ShouldContain(y => y.Year == 2024 && y.Sightings == 1);
    }

    [Fact]
    public async Task Visitor_countries_only_counts_visitors_who_submitted_data_and_orders_descending()
    {
        await this.SeedAsync(db =>
        {
            db.Visitors.Add(new Visitor { Country = "United Kingdom", IsDataSubmitted = true, Ts = DateTime.UtcNow });
            db.Visitors.Add(new Visitor { Country = "United Kingdom", IsDataSubmitted = true, Ts = DateTime.UtcNow });
            db.Visitors.Add(new Visitor { Country = "France", IsDataSubmitted = true, Ts = DateTime.UtcNow });
            // Never submitted data — just browsed. Must not be counted.
            db.Visitors.Add(new Visitor { Country = "Germany", IsDataSubmitted = false, Ts = DateTime.UtcNow });
            return Task.CompletedTask;
        });

        var client = this.CreateClient();
        var stats = await client.GetFromJsonAsync<StatisticsResponse>("/statistics");

        stats!.VisitorCountries.ShouldNotContain(c => c.Country == "Germany");
        stats.VisitorCountries.ShouldContain(c => c.Country == "United Kingdom" && c.Visitors == 2);
        stats.VisitorCountries.ShouldContain(c => c.Country == "France" && c.Visitors == 1);
        stats.VisitorCountries.First().Country.ShouldBe("United Kingdom");
    }

    [Fact]
    public async Task Oldest_living_birds_requires_a_sighting_and_never_exposes_the_metal_ring()
    {
        await this.SeedAsync(async db =>
        {
            // Ringed 2015, alive, has a sighting — should appear.
            db.Birds.Add(SeedData.Bird(metalRing: "GJ0001", colourRingCode: "S1", ts: new DateTime(2015, 1, 1, 0, 0, 0, DateTimeKind.Utc), alive: true));
            // Ringed 2020, alive, has a sighting — should appear, but after GJ0001.
            db.Birds.Add(SeedData.Bird(metalRing: "GJ0002", colourRingCode: "S2", ts: new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), alive: true));
            // Dead — excluded even though it's the oldest and has a sighting.
            db.Birds.Add(SeedData.Bird(metalRing: "GJ0003", colourRingCode: "S3", ts: new DateTime(2010, 1, 1, 0, 0, 0, DateTimeKind.Utc), alive: false));
            // Ringed 2001 (the oldest of all), alive, but never re-sighted — the exact scenario
            // from the user's example: ringed long ago but with no evidence it's still around.
            db.Birds.Add(SeedData.Bird(metalRing: "GJ0005", colourRingCode: "S5", ts: new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc), alive: true));
            // Alive, has a sighting, but no colour ring code — can't be shown by colour ring, so excluded.
            db.Birds.Add(SeedData.Bird(metalRing: "GJ0006", colourRingCode: null!, ts: new DateTime(2012, 1, 1, 0, 0, 0, DateTimeKind.Utc), alive: true));
            // Ringed 1990 — would head the list — but ColourRingCode is "" (legacy data has this
            // instead of NULL). A bare `!= null` check would let it through with a blank label
            // and a broken /bird/ link.
            db.Birds.Add(SeedData.Bird(metalRing: "GJ0007", colourRingCode: "", ts: new DateTime(1990, 1, 1, 0, 0, 0, DateTimeKind.Utc), alive: true));
            // Ringed 1991 — same issue but with a whitespace-only code instead of empty.
            db.Birds.Add(SeedData.Bird(metalRing: "GJ0008", colourRingCode: "   ", ts: new DateTime(1991, 1, 1, 0, 0, 0, DateTimeKind.Utc), alive: true));
            await db.SaveChangesAsync();

            db.Spotlogs.Add(SeedData.Sighting("GJ0001"));
            db.Spotlogs.Add(SeedData.Sighting("GJ0002"));
            db.Spotlogs.Add(SeedData.Sighting("GJ0003"));
            db.Spotlogs.Add(SeedData.Sighting("GJ0006"));
            db.Spotlogs.Add(SeedData.Sighting("GJ0007"));
            db.Spotlogs.Add(SeedData.Sighting("GJ0008"));
        });

        var client = this.CreateClient();
        var stats = await client.GetFromJsonAsync<StatisticsResponse>("/statistics");

        stats!.OldestLivingBirds.Count.ShouldBe(2);
        stats.OldestLivingBirds[0].ColourRingCode.ShouldBe("S1");
        stats.OldestLivingBirds[1].ColourRingCode.ShouldBe("S2");
        stats.OldestLivingBirds[0].YearsSinceRinging.ShouldBeGreaterThan(stats.OldestLivingBirds[1].YearsSinceRinging);
    }

    [Fact]
    public async Task Oldest_living_birds_ranks_by_span_to_the_last_sighting_not_years_since_ringing_to_today()
    {
        await this.SeedAsync(async db =>
        {
            // Ringed long ago but only ever seen once, shortly after ringing — a 1-year
            // confirmed span. Ranking by "today minus ringing date" would put this bird first
            // (it'd show ~25 years); ranking by confirmed span must put it last.
            db.Birds.Add(SeedData.Bird(metalRing: "GJ0101", colourRingCode: "T1", ts: new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc), alive: true));
            // Ringed more recently, but re-sighted repeatedly over a decade — a 10-year
            // confirmed span, longer than GJ0101's even though it was ringed later.
            db.Birds.Add(SeedData.Bird(metalRing: "GJ0102", colourRingCode: "T2", ts: new DateTime(2015, 1, 1, 0, 0, 0, DateTimeKind.Utc), alive: true));
            await db.SaveChangesAsync();

            db.Spotlogs.Add(SeedData.Sighting("GJ0101", ts: new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            db.Spotlogs.Add(SeedData.Sighting("GJ0102", ts: new DateTime(2016, 6, 1, 0, 0, 0, DateTimeKind.Utc)));
            // The most recent sighting is what counts — not the first or the count of rows.
            db.Spotlogs.Add(SeedData.Sighting("GJ0102", ts: new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        });

        var client = this.CreateClient();
        var stats = await client.GetFromJsonAsync<StatisticsResponse>("/statistics");

        var ordered = stats!.OldestLivingBirds.ToList();
        var t1 = ordered.Single(b => b.ColourRingCode == "T1");
        var t2 = ordered.Single(b => b.ColourRingCode == "T2");

        t1.YearsSinceRinging.ShouldBe(1);
        t2.YearsSinceRinging.ShouldBe(10);
        ordered.IndexOf(t2).ShouldBeLessThan(ordered.IndexOf(t1));
    }

    [Fact]
    public async Task Oldest_living_birds_excludes_a_bird_with_no_recorded_colour_even_with_the_longest_span()
    {
        await this.SeedAsync(async db =>
        {
            // The longest confirmed span of all — ringed 1990, last seen 2025 — but with no
            // ColourRingColour on record. It can't be shown by colour ring, so it must be
            // excluded entirely, not just relabelled.
            var noColour = SeedData.Bird(metalRing: "GJ0201", colourRingCode: "T9", ts: new DateTime(1990, 1, 1, 0, 0, 0, DateTimeKind.Utc), alive: true);
            noColour.ColourRingColour = null;
            db.Birds.Add(noColour);
            db.Birds.Add(SeedData.Bird(metalRing: "GJ0202", colourRingCode: "T8", ts: new DateTime(2015, 1, 1, 0, 0, 0, DateTimeKind.Utc), alive: true));
            await db.SaveChangesAsync();

            db.Spotlogs.Add(SeedData.Sighting("GJ0201", ts: new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            db.Spotlogs.Add(SeedData.Sighting("GJ0202", ts: new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        });

        var client = this.CreateClient();
        var stats = await client.GetFromJsonAsync<StatisticsResponse>("/statistics");

        stats!.OldestLivingBirds.ShouldNotContain(b => b.ColourRingCode == "T9");
        stats.OldestLivingBirds.ShouldContain(b => b.ColourRingCode == "T8");
    }

    [Fact]
    public async Task Oldest_living_birds_exposes_the_colour_needed_to_disambiguate_a_reused_code()
    {
        // A reused colour ring code (Red 1ZF vs Green 1ZF) is exactly the scenario where a
        // /bird/:ring link built from the code alone can land on the wrong bird — the chart
        // must expose the colour so the frontend can pin the correct one.
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ0301", colourRingCode: "1ZF", colourRingColour: "Red", ts: new DateTime(2010, 1, 1, 0, 0, 0, DateTimeKind.Utc), alive: true));
            await db.SaveChangesAsync();

            db.Spotlogs.Add(SeedData.Sighting("GJ0301", ts: new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        });

        var client = this.CreateClient();
        var stats = await client.GetFromJsonAsync<StatisticsResponse>("/statistics");

        var bird = stats!.OldestLivingBirds.ShouldHaveSingleItem();
        bird.ColourRingColour.ShouldBe("Red");
        bird.Ring.ShouldBe("Red 1ZF");
    }

    [Fact]
    public async Task Oldest_living_birds_excludes_a_bird_with_the_legacy_zero_date_sentinel_as_its_ringing_date()
    {
        // The real legacy sentinel is the literal MySQL "0000-00-00" datetime, which is only
        // converted to DateTime.MinValue when EF *materializes* a row — a Where clause is
        // translated to SQL and evaluated against the raw '0000-00-00' value, so seeding via EF
        // (which would store '0001-01-01') would not actually exercise the filter this test is
        // meant to prove. Insert the true sentinel with raw SQL instead.
        await this.SeedAsync(async db =>
        {
            await db.Database.ExecuteSqlRawAsync(
                "SET SESSION sql_mode=''; " +
                "INSERT INTO birdbto (MetalRing, Alive, ColourRingCode, ColourRingColour, Ts) " +
                "VALUES ('GJ0401', 1, 'Z1', 'White', '0000-00-00 00:00:00');");
            db.Birds.Add(SeedData.Bird(metalRing: "GJ0402", colourRingCode: "Z2", ts: new DateTime(2015, 1, 1, 0, 0, 0, DateTimeKind.Utc), alive: true));
            await db.SaveChangesAsync();

            db.Spotlogs.Add(SeedData.Sighting("GJ0401", ts: new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            db.Spotlogs.Add(SeedData.Sighting("GJ0402", ts: new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
        });

        var client = this.CreateClient();
        var stats = await client.GetFromJsonAsync<StatisticsResponse>("/statistics");

        stats!.OldestLivingBirds.ShouldNotContain(b => b.ColourRingCode == "Z1");
        stats.OldestLivingBirds.ShouldContain(b => b.ColourRingCode == "Z2");
    }
}
