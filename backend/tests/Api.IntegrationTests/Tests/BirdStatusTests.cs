namespace Api.IntegrationTests.Tests;

using System.Net;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

/// <summary>
/// bird.Alive must always reflect the sighting with the latest Ts, not simply "the last one
/// submitted" — a backdated report must never override a more recent sighting's status.
/// </summary>
public sealed class BirdStatusTests : IntegrationTestBase
{
    private const string Ring = "F:D01";
    private const string MetalRing = "GJSTATUS1";

    public BirdStatusTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Backdated_dead_report_does_not_kill_a_bird_seen_alive_more_recently()
    {
        var now = this.Factory.Clock.UtcNow;
        await this.SeedBirdWithLatestSightingAsync(alive: true, latestSightingTs: now.AddDays(-5), latestIsAlive: true);

        var response = await this.PostSightingAsync(date: now.AddDays(-30), status: "Dead");

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await this.LoadBirdAliveAsync()).ShouldBeTrue();
    }

    [Fact]
    public async Task Backdated_alive_report_over_a_dead_bird_is_saved_without_reviving_it()
    {
        var now = this.Factory.Clock.UtcNow;
        await this.SeedBirdWithLatestSightingAsync(alive: false, latestSightingTs: now.AddDays(-5), latestIsAlive: false);

        var response = await this.PostSightingAsync(date: now.AddDays(-30), status: "Alive");

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await this.LoadBirdAliveAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task Reporting_alive_more_recently_than_a_recorded_death_is_rejected()
    {
        var now = this.Factory.Clock.UtcNow;
        await this.SeedBirdWithLatestSightingAsync(alive: false, latestSightingTs: now.AddDays(-30), latestIsAlive: false);

        var response = await this.PostSightingAsync(date: now, status: "Alive");

        response.StatusCode.ShouldBe((HttpStatusCode)422);
    }

    [Fact]
    public async Task A_new_most_recent_sighting_updates_the_birds_current_status()
    {
        var now = this.Factory.Clock.UtcNow;
        await this.SeedBirdWithLatestSightingAsync(alive: true, latestSightingTs: now.AddDays(-30), latestIsAlive: true);

        var response = await this.PostSightingAsync(date: now, status: "Dead");

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await this.LoadBirdAliveAsync()).ShouldBeFalse();
    }

    [Fact]
    public async Task A_manual_alive_override_survives_a_new_most_recent_public_sighting_that_would_otherwise_flip_it()
    {
        var now = this.Factory.Clock.UtcNow;
        await this.SeedAsync(async db =>
        {
            // An admin has manually corrected this bird to Alive, overriding whatever its
            // spotlogs would otherwise derive.
            var bird = SeedData.Bird(MetalRing, Ring, "F", alive: true);
            bird.AliveManualOverride = true;
            bird.AliveOverrideSetUtc = now;
            db.Birds.Add(bird);
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting(MetalRing, ts: now.AddDays(-30), isAlive: true));
        });

        // The most recent sighting on file — would normally become the new current status.
        var response = await this.PostSightingAsync(date: now, status: "Dead");

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await this.LoadBirdAliveAsync()).ShouldBeTrue();
    }

    private async Task SeedBirdWithLatestSightingAsync(bool alive, DateTime latestSightingTs, bool latestIsAlive) =>
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(MetalRing, Ring, "F", alive: alive));
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting(MetalRing, ts: latestSightingTs, isAlive: latestIsAlive));
        });

    private Task<HttpResponseMessage> PostSightingAsync(DateTime date, string status)
    {
        var client = this.CreateClient();
        var form = new MultipartFormDataContent
        {
            { new StringContent(Ring), "ColourRingCode" },
            { new StringContent("F"), "RingColour" },
            { new StringContent(status), "Status" },
            { new StringContent("HerringGull"), "Species" },
            { new StringContent(date.ToString("yyyy-MM-dd")), "Date" },
            { new StringContent("51.38"), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
        };

        return client.PostAsync("/sightings", form);
    }

    private async Task<bool> LoadBirdAliveAsync()
    {
        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == MetalRing);
        return bird.Alive;
    }
}
