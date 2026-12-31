namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Domain.Entities;
using Shouldly;
using Xunit;

public sealed class AdminUsersTests : IntegrationTestBase
{
    private const string Email = "ann@example.test";

    public AdminUsersTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Lists_accounts_with_their_status_sighting_count_and_followed_birds()
    {
        var annId = await this.CreateUserAsync(Email, "Ann", "Observer");
        await this.CreateClient().PostAsJsonAsync(
            "/auth/register", new { firstName = "Bea", surname = "Pending", email = "bea@example.test" });
        var sighting = SeedData.Sighting("GJ1234", email: Email);
        sighting.UserId = annId;
        var bird = SeedData.Bird("GJ1234", "J64", "Orange");
        await this.SeedAsync(db =>
        {
            db.Birds.Add(bird);
            db.Spotlogs.Add(sighting);
            // Sent without signing in, so not counted against the account.
            db.Spotlogs.Add(SeedData.Sighting("GJ1234", email: Email));
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJ1234", Email = Email });
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJ9999", Email = Email, IsActive = false });
            return Task.CompletedTask;
        });
        var admin = await this.CreateAuthenticatedClientAsync();

        var users = (await admin.GetFromJsonAsync<JsonElement>("/admin/users")).EnumerateArray().ToList();

        users.Count.ShouldBe(2);
        var ann = users.Single(u => u.GetProperty("id").GetString() == annId);
        ann.GetProperty("firstName").GetString().ShouldBe("Ann");
        ann.GetProperty("surname").GetString().ShouldBe("Observer");
        ann.GetProperty("email").GetString().ShouldBe(Email);
        ann.GetProperty("status").GetString().ShouldBe("active");
        ann.GetProperty("sightingCount").GetInt32().ShouldBe(1);
        ann.GetProperty("registeredAtUtc").GetString().ShouldNotBeNullOrEmpty();
        var followed = ann.GetProperty("followedBirds").EnumerateArray().ShouldHaveSingleItem();
        followed.GetProperty("birdPublicId").GetString().ShouldBe(bird.PublicId);
        followed.GetProperty("ring").GetString().ShouldNotBeNullOrEmpty();
        users.Single(u => u.GetProperty("id").GetString() != annId)
            .GetProperty("status").GetString().ShouldBe("unconfirmed");
    }

    [Fact]
    public async Task Each_account_gets_only_its_own_followed_birds()
    {
        var annId = await this.CreateUserAsync(Email);
        var beaId = await this.CreateUserAsync("bea@example.test", "Bea", "Watcher");
        await this.SeedAsync(db =>
        {
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJ1111", Email = "ANN@Example.test" });
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJ2222", Email = "bea@example.test" });
            return Task.CompletedTask;
        });
        var admin = await this.CreateAuthenticatedClientAsync();

        var users = (await admin.GetFromJsonAsync<JsonElement>("/admin/users")).EnumerateArray().ToList();

        string? RingOf(string id) => users.Single(u => u.GetProperty("id").GetString() == id)
            .GetProperty("followedBirds").EnumerateArray().ShouldHaveSingleItem().GetProperty("ring").GetString();
        RingOf(annId).ShouldBe("GJ1111");
        RingOf(beaId).ShouldBe("GJ2222");
    }

    [Fact]
    public async Task Sightings_can_be_filtered_by_account()
    {
        var annId = await this.CreateUserAsync(Email);
        var own = SeedData.Sighting("GJ1234", email: Email);
        own.UserId = annId;
        await this.SeedAsync(db =>
        {
            db.Spotlogs.AddRange(own, SeedData.Sighting("GJ1234", email: Email));
            return Task.CompletedTask;
        });
        var admin = await this.CreateAuthenticatedClientAsync();

        var page = await admin.GetFromJsonAsync<JsonElement>($"/admin/sightings?userId={annId}");

        page.GetProperty("totalCount").GetInt32().ShouldBe(1);
        page.GetProperty("items").EnumerateArray().ShouldHaveSingleItem()
            .GetProperty("spotId").GetInt32().ShouldBe(own.SpotId);
    }

    [Fact]
    public async Task Removing_an_observer_who_has_an_account_is_refused()
    {
        await this.CreateUserAsync(Email);
        await this.SeedAsync(db =>
        {
            db.EmailContacts.Add(new EmailContact { Address = Email, Name = "Ann Observer" });
            return Task.CompletedTask;
        });
        var admin = await this.CreateAuthenticatedClientAsync();

        var response = await admin.DeleteAsync($"/admin/observers/{Email}");

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()
            .ShouldBe("observer_has_account");
    }
}
