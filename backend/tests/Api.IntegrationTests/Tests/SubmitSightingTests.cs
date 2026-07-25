namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Sightings.Submit;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

public sealed class SubmitSightingTests : IntegrationTestBase
{
    public SubmitSightingTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Valid_submission_creates_a_spotlog_row_and_returns_201()
    {
        await this.SeedBirdAsync(metalRing: "GJ0001", colourRingCode: "F:J64", colourRingColour: "Orange");
        var client = this.CreateClient();

        var response = await client.PostAsync("/sightings", BuildForm(colourRingCode: "F:J64", ringColour: "Orange"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = await response.Content.ReadFromJsonAsync<SubmitSightingResponse>();
        body!.MetalRing.ShouldBe("GJ0001");

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
        var stored = await dbContext.Spotlogs.SingleAsync(s => s.SpotId == body.SpotId);
        stored.MetalRing.ShouldBe("GJ0001");
        stored.IsAlive.ShouldBeTrue();
    }

    [Fact]
    public async Task Submitting_an_unknown_colour_ring_returns_422_with_colour_ring_not_found()
    {
        var client = this.CreateClient();

        var response = await client.PostAsync("/sightings", BuildForm(colourRingCode: "F:X99", ringColour: "Orange"));

        response.StatusCode.ShouldBe((HttpStatusCode)422);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("colour_ring_not_found");
    }

    [Fact]
    public async Task Submitting_the_wrong_species_for_a_known_bird_returns_422_with_species_mismatch()
    {
        await this.SeedBirdAsync(metalRing: "GJ0002", colourRingCode: "F:J65", colourRingColour: "Orange", specie: "Lesser Black-backed Gull");
        var client = this.CreateClient();

        var response = await client.PostAsync(
            "/sightings",
            BuildForm(colourRingCode: "F:J65", ringColour: "Orange", species: "HerringGull"));

        response.StatusCode.ShouldBe((HttpStatusCode)422);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("species_mismatch");
    }

    [Fact]
    public async Task Reporting_a_dead_bird_as_alive_returns_422_with_bird_marked_dead()
    {
        await this.SeedBirdAsync(metalRing: "GJ0003", colourRingCode: "F:J66", colourRingColour: "Orange", alive: false);
        var client = this.CreateClient();

        var response = await client.PostAsync(
            "/sightings",
            BuildForm(colourRingCode: "F:J66", ringColour: "Orange", status: "Alive"));

        response.StatusCode.ShouldBe((HttpStatusCode)422);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("bird_marked_dead");
    }

    [Fact]
    public async Task Submitting_a_future_date_returns_400_with_validation_errors()
    {
        await this.SeedBirdAsync(metalRing: "GJ0004", colourRingCode: "F:J67", colourRingColour: "Orange");
        var client = this.CreateClient();

        // The validator checks DateOnly.FromDateTime(DateTime.UtcNow) directly, not the
        // injectable clock, so the future date has to be relative to real wall-clock time.
        var futureDate = DateTime.UtcNow.AddDays(10).ToString("yyyy-MM-dd");
        var response = await client.PostAsync(
            "/sightings",
            BuildForm(colourRingCode: "F:J67", ringColour: "Orange", date: futureDate));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!.ShouldContainKey("errors");
    }

    [Fact]
    public async Task Two_concurrent_submissions_for_the_same_ring_and_email_both_succeed()
    {
        await this.SeedBirdAsync(metalRing: "GJ0005", colourRingCode: "F:J68", colourRingColour: "Orange");
        var client = this.CreateClient();
        const string email = "racer@example.test";

        var first = client.PostAsync(
            "/sightings",
            BuildForm(colourRingCode: "F:J68", ringColour: "Orange", email: email));
        var second = client.PostAsync(
            "/sightings",
            BuildForm(colourRingCode: "F:J68", ringColour: "Orange", email: email));
        var responses = await Task.WhenAll(first, second);

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Created);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
        var spotlogCount = await dbContext.Spotlogs.CountAsync(s => s.MetalRing == "GJ0005");
        spotlogCount.ShouldBe(2);
        var subscriberCount = await dbContext.RingSubscribers.CountAsync(r => r.MetalRing == "GJ0005" && r.Email == email);
        subscriberCount.ShouldBe(1);
    }

    [Fact]
    public async Task Photo_storage_failing_partway_through_leaves_no_spotlog_behind()
    {
        await this.SeedBirdAsync(metalRing: "GJ0006", colourRingCode: "F:J70", colourRingColour: "Orange");
        this.Factory.PhotoStorage.FailOnCall = 2;
        var client = this.CreateClient();

        var form = BuildForm(colourRingCode: "F:J70", ringColour: "Orange");
        form.Add(JpegContent(), "Photos", "one.jpg");
        form.Add(JpegContent(), "Photos", "two.jpg");

        var response = await client.PostAsync("/sightings", form);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
        var spotlogCount = await dbContext.Spotlogs.CountAsync(s => s.MetalRing == "GJ0006");
        spotlogCount.ShouldBe(0);
    }

    private static readonly byte[] ValidJpegBytes =
        [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01];

    private static ByteArrayContent JpegContent()
    {
        var content = new ByteArrayContent(ValidJpegBytes);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        return content;
    }

    private async Task SeedBirdAsync(
        string metalRing,
        string colourRingCode,
        string colourRingColour,
        string specie = "Herring Gull",
        bool alive = true) =>
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing, colourRingCode, colourRingColour, specie, alive));
            return Task.CompletedTask;
        });

    private static MultipartFormDataContent BuildForm(
        string colourRingCode,
        string ringColour,
        string status = "Alive",
        string species = "HerringGull",
        string? date = null,
        string? email = null)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(colourRingCode), "ColourRingCode" },
            { new StringContent(ringColour), "RingColour" },
            { new StringContent(status), "Status" },
            { new StringContent(species), "Species" },
            { new StringContent(date ?? "2026-01-10"), "Date" },
            { new StringContent("51.38"), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
        };

        if (email is not null)
        {
            form.Add(new StringContent(email), "Email");
        }

        return form;
    }
}
