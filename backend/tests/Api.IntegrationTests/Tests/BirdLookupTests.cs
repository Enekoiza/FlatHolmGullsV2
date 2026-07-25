namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Birds.Lookup;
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
    public async Task Lookup_for_an_unknown_ring_returns_404()
    {
        var client = this.CreateClient();

        var response = await client.GetAsync("/birds/lookup?metalRing=DOES-NOT-EXIST");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
