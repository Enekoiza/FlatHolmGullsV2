namespace Api.IntegrationTests.Tests;

using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Admin;
using Application.Features.Birds.Lookup;
using Shouldly;
using Xunit;

/// <summary>
/// MySQL's utf8mb4_general_ci collation makes "fa12345" and "FA12345" equal in a SQL WHERE/JOIN,
/// but legacy data can have spotlog.MetalRing and birdbto.MetalRing differ only by case. Any
/// in-memory re-matching (dictionaries, LINQ-to-objects) after the SQL round-trip must use
/// StringComparer.OrdinalIgnoreCase or those rows silently vanish from the results.
/// </summary>
public sealed class RingCasingTests : IntegrationTestBase
{
    public RingCasingTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Lookup_matches_a_sighting_whose_metal_ring_casing_differs_from_the_birds()
    {
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "FA12345", colourRingCode: "C10", colourRingColour: "Blue"));
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting("fa12345"));
        });

        var client = this.CreateClient();

        var response = await client.GetFromJsonAsync<BirdLookupResponse>("/birds/lookup?metalRing=FA12345");

        var record = response!.Birds.ShouldHaveSingleItem();
        record.Sightings.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Admin_sightings_resolve_ring_and_species_despite_casing_mismatch()
    {
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "FB99999", colourRingCode: "C20", colourRingColour: "Green"));
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting("fb99999"));
        });

        var client = await this.CreateAuthenticatedClientAsync();

        var page = await client.GetFromJsonAsync<SightingsPageDto>("/admin/sightings");

        var row = page!.Items.ShouldHaveSingleItem();
        row.ColourRingCode.ShouldBe("C20");
        row.Species.ShouldBe("Herring Gull");
    }
}
