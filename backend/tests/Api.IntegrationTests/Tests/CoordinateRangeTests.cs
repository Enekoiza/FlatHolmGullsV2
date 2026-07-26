namespace Api.IntegrationTests.Tests;

using System.Net;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Shouldly;
using Xunit;

/// <summary>Regression coverage for decimal(22,20) rejecting any longitude beyond roughly ±100.</summary>
public sealed class CoordinateRangeTests : IntegrationTestBase
{
    public CoordinateRangeTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Theory]
    [InlineData("35.68", "139.69", "101")]   // Tokyo
    [InlineData("34.05", "-118.24", "102")]  // Los Angeles
    [InlineData("-33.87", "151.21", "103")]  // Sydney
    [InlineData("10.0", "179.9999", "104")]  // near the antimeridian
    [InlineData("-10.0", "-179.9999", "105")]
    public async Task Sighting_at_a_real_world_longitude_is_accepted(string latitude, string longitude, string code)
    {
        // Ring codes are explicit InlineData values (not derived from GetHashCode, which is
        // randomised per process in .NET Core) so seeded MetalRings never collide across runs.
        var ring = $"F:{code}";
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJCOORD" + code, ring, "Orange"));
            return Task.CompletedTask;
        });

        var client = this.CreateClient();
        var form = new MultipartFormDataContent
        {
            { new StringContent(ring), "ColourRingCode" },
            { new StringContent("Orange"), "RingColour" },
            { new StringContent("Alive"), "Status" },
            { new StringContent("HerringGull"), "Species" },
            { new StringContent("2026-01-10"), "Date" },
            { new StringContent(latitude), "Latitude" },
            { new StringContent(longitude), "Longitude" },
        };

        var response = await client.PostAsync("/sightings", form);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }
}
