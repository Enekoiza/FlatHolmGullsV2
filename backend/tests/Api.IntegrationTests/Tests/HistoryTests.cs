namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

public sealed class HistoryTests : IntegrationTestBase
{
    private const string Email = "jose@example.test";

    public HistoryTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    // Seeds one sighting sent with the account and, around it, anonymous ones and someone else's.
    private async Task<(HttpClient Client, int Own, int Anonymous, int Accented, int Other)> SeedAsync()
    {
        var userId = await this.CreateUserAsync(Email);
        var otherId = await this.CreateUserAsync("bea@example.test");
        var own = SeedData.Sighting("GJ1234", new DateTime(2026, 3, 1), email: Email);
        own.UserId = userId;
        var anonymous = SeedData.Sighting("GJ1234", new DateTime(2026, 2, 1), email: "JOSE@example.test");
        var accented = SeedData.Sighting("GJ1234", new DateTime(2026, 1, 3), email: "josé@example.test");
        var other = SeedData.Sighting("GJ1234", new DateTime(2026, 1, 2), email: Email);
        other.UserId = otherId;

        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJ1234", "J64", "Orange"));
            db.Spotlogs.AddRange(own, anonymous, accented, other);
            return Task.CompletedTask;
        });

        return (await this.SignInAsync(Email), own.SpotId, anonymous.SpotId, accented.SpotId, other.SpotId);
    }

    private async Task<Spotlog> FindAsync(int spotId)
    {
        using var scope = this.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        return await db.Spotlogs.AsNoTracking().SingleAsync(s => s.SpotId == spotId);
    }

    [Fact]
    public async Task Lists_the_accounts_sightings_and_anonymous_ones_with_its_email_newest_first()
    {
        var seeded = await this.SeedAsync();

        var items = await seeded.Client.GetFromJsonAsync<JsonElement>("/account/history");

        var rows = items.EnumerateArray().ToList();
        rows.Select(r => r.GetProperty("spotId").GetInt32()).ShouldBe([seeded.Own, seeded.Anonymous]);
        rows.Select(r => r.GetProperty("sentWithAccount").GetBoolean()).ShouldBe([true, false]);
        rows[0].GetProperty("ring").GetString().ShouldNotBeNullOrEmpty();
        rows[0].GetProperty("birdPublicId").GetString().ShouldNotBeNullOrEmpty();
        rows[0].GetProperty("placeName").GetString().ShouldBe("Flat Holm");
    }

    [Fact]
    public async Task Not_mine_removes_the_email_from_an_anonymous_sighting()
    {
        var seeded = await this.SeedAsync();

        var response = await seeded.Client.DeleteAsync($"/account/history/{seeded.Anonymous}/email");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await this.FindAsync(seeded.Anonymous)).Email.ShouldBeNull();
    }

    [Fact]
    public async Task Not_mine_only_reaches_anonymous_sightings_with_the_users_own_email()
    {
        var seeded = await this.SeedAsync();

        foreach (var spotId in new[] { seeded.Own, seeded.Accented, seeded.Other })
        {
            var response = await seeded.Client.DeleteAsync($"/account/history/{spotId}/email");

            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            (await this.FindAsync(spotId)).Email.ShouldNotBeNull();
        }
    }

    [Fact]
    public async Task Needs_a_public_account()
    {
        var anonymous = await this.CreateClient().GetAsync("/account/history");
        var admin = await (await this.CreateAuthenticatedClientAsync()).GetAsync("/account/history");

        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        admin.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
