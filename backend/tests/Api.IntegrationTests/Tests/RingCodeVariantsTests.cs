namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Admin.Import;
using Application.Features.Birds.Lookup;
using Shouldly;
using Xunit;

/// <summary>
/// Colour ring codes exist in the database in two legitimate forms — prefixed ("F:J64") and
/// bare ("J64") — depending on whether the bird arrived via the public form or the admin
/// import. Every write and read path must accept and match either form regardless of which one
/// is stored, or a whole class of imported birds becomes unreportable and unlookupable.
/// </summary>
public sealed class RingCodeVariantsTests : IntegrationTestBase
{
    public RingCodeVariantsTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Bird_imported_with_a_bare_colour_ring_code_can_be_reported_using_the_prefixed_form()
    {
        const string csv = "RingNo,LeftLegBelow,Date\nGJRT001,W(R01),01/01/2020\n";

        var client = await this.CreateAuthenticatedClientAsync();
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes(csv));
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(fileContent, "file", "birds.csv");
        form.Add(new StringContent(JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [ImportFields.MetalRing] = "RingNo",
            [ImportFields.Date] = "Date",
            [ImportFields.LeftColourRing] = "LeftLegBelow",
        })), "mapping");

        var importResponse = await client.PostAsync("/admin/import/commit", form);
        importResponse.EnsureSuccessStatusCode();

        // The parser stores the bare form ("R01", colour "White") for a "W(R01)" cell.
        var anonymousClient = this.CreateClient();
        var sightingForm = new MultipartFormDataContent
        {
            { new StringContent("F:R01"), "ColourRingCode" },
            { new StringContent("White"), "RingColour" },
            { new StringContent("Alive"), "Status" },
            { new StringContent("HerringGull"), "Species" },
            { new StringContent("2026-01-10"), "Date" },
            { new StringContent("51.38"), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
        };

        var response = await anonymousClient.PostAsync("/sightings", sightingForm);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Bird_seeded_with_a_prefixed_colour_ring_code_can_be_reported_using_the_bare_form()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJRT002", "F:R02", "Orange"));
            return Task.CompletedTask;
        });

        var client = this.CreateClient();
        var form = new MultipartFormDataContent
        {
            { new StringContent("R02"), "ColourRingCode" },
            { new StringContent("Orange"), "RingColour" },
            { new StringContent("Alive"), "Status" },
            { new StringContent("HerringGull"), "Species" },
            { new StringContent("2026-01-10"), "Date" },
            { new StringContent("51.38"), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
        };

        var response = await client.PostAsync("/sightings", form);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Bird_seeded_with_a_digit_letter_letter_colour_ring_code_can_be_reported_using_the_prefixed_form()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJRT005", "6JK", "White"));
            return Task.CompletedTask;
        });

        var client = this.CreateClient();
        var form = new MultipartFormDataContent
        {
            { new StringContent("F:6JK"), "ColourRingCode" },
            { new StringContent("White"), "RingColour" },
            { new StringContent("Alive"), "Status" },
            { new StringContent("HerringGull"), "Species" },
            { new StringContent("2026-01-10"), "Date" },
            { new StringContent("51.38"), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
        };

        var response = await client.PostAsync("/sightings", form);

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Lookup_by_colour_ring_code_matches_regardless_of_stored_prefix()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJRT003", "R03", "Blue"));
            return Task.CompletedTask;
        });

        var client = this.CreateClient();
        var response = await client.GetFromJsonAsync<BirdLookupResponse>("/birds/lookup?colourRingCode=F:R03");

        response!.Birds.ShouldHaveSingleItem();
        response.Birds[0].Bird.MetalRing.ShouldBe("GJRT003");
    }

    [Fact]
    public async Task Lookup_by_metal_ring_falls_back_to_a_colour_ring_match_when_nothing_matches_the_metal_ring()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJRT004", "R04", "Green"));
            return Task.CompletedTask;
        });

        // The frontend can't always tell a bare colour ring code apart from a metal ring by
        // shape alone, so it sends it as metalRing first — the backend must still find the bird.
        var client = this.CreateClient();
        var response = await client.GetFromJsonAsync<BirdLookupResponse>("/birds/lookup?metalRing=R04");

        response!.Birds.ShouldHaveSingleItem();
        response.Birds[0].Bird.MetalRing.ShouldBe("GJRT004");
    }
}
