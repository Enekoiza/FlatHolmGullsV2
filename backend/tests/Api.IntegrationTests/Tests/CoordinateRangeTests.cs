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
    [InlineData("35.68", "139.69")]   // Tokyo
    [InlineData("34.05", "-118.24")]  // Los Angeles
    [InlineData("-33.87", "151.21")]  // Sydney
    [InlineData("10.0", "179.9999")]  // near the antimeridian
    [InlineData("-10.0", "-179.9999")]
    public async Task Sighting_at_a_real_world_longitude_is_accepted(string latitude, string longitude)
    {
        var ring = $"F:{Math.Abs(longitude.GetHashCode()) % 900 + 100}";
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJCOORD" + ring[2..], ring, "Orange"));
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
