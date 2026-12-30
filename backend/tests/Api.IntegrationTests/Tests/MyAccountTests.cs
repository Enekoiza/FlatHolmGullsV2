namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Headers;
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

public sealed class MyAccountTests : IntegrationTestBase
{
    private const string Email = "ann@example.test";
    private const string NewPassword = "a brand new passphrase";

    public MyAccountTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    private async Task<T> QueryAsync<T>(Func<FlatHolmGullsDbContext, Task<T>> query)
    {
        using var scope = this.Factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>());
    }

    [Fact]
    public async Task Shows_and_changes_the_name()
    {
        var client = await this.CreateUserClientAsync(Email, "Ann", "Observer");
        await this.SeedAsync(db =>
        {
            db.EmailContacts.Add(new EmailContact { Address = Email, Name = "Ann Observer" });
            return Task.CompletedTask;
        });

        var response = await client.PutAsJsonAsync("/account", new { firstName = "Anne", surname = "Watcher" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var details = await client.GetFromJsonAsync<JsonElement>("/account");
        details.GetProperty("firstName").GetString().ShouldBe("Anne");
        details.GetProperty("surname").GetString().ShouldBe("Watcher");
        details.GetProperty("email").GetString().ShouldBe(Email);
        (await this.QueryAsync(db => db.EmailContacts.SingleAsync())).Name.ShouldBe("Anne Watcher");
    }

    [Fact]
    public async Task Changing_the_password_requires_the_current_one()
    {
        var client = await this.CreateUserClientAsync(Email);

        var response = await client.PutAsJsonAsync(
            "/account/password", new { currentPassword = "not my password", newPassword = NewPassword });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()
            .ShouldBe("wrong_password");
    }

    [Fact]
    public async Task Changing_the_password_discards_pending_links()
    {
        var userId = await this.CreateUserAsync(Email);
        var client = await this.SignInAsync(Email);
        await this.SeedAsync(db =>
        {
            db.AccountTokens.Add(new AccountToken
            {
                UserId = userId,
                TokenHash = new string('a', 64),
                CreatedTs = this.Factory.Clock.UtcNow,
                ExpiresTs = this.Factory.Clock.UtcNow.AddHours(1),
            });
            return Task.CompletedTask;
        });

        var response = await client.PutAsJsonAsync(
            "/account/password", new { currentPassword = UserPassword, newPassword = NewPassword });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await this.QueryAsync(db => db.AccountTokens.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task Changing_the_password_replaces_the_session()
    {
        var client = await this.CreateUserClientAsync(Email);

        var response = await client.PutAsJsonAsync(
            "/account/password", new { currentPassword = UserPassword, newPassword = NewPassword });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/account")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var session = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session.GetProperty("accessToken").GetString());
        (await client.GetAsync("/account")).StatusCode.ShouldBe(HttpStatusCode.OK);
        await this.SignInAsync(Email, NewPassword);
    }

    [Fact]
    public async Task Deleting_requires_the_password()
    {
        var client = await this.CreateUserClientAsync(Email);

        var response = await client.PostAsJsonAsync("/account/delete", new { password = "not my password" });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await this.QueryAsync(db => db.UserProfiles.CountAsync())).ShouldBe(1);
    }

    [Fact]
    public async Task Deleting_keeps_the_sightings_with_their_name_and_email_and_ends_subscriptions()
    {
        var userId = await this.CreateUserAsync(Email);
        var sighting = SeedData.Sighting("GJ1234", email: Email);
        sighting.UserId = userId;
        await this.SeedAsync(db =>
        {
            db.Spotlogs.Add(sighting);
            db.EmailContacts.Add(new EmailContact { Address = Email, Name = "Ann Observer" });
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJ1234", Email = Email });
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJ1234", Email = "bea@example.test" });
            db.EmailPreferenceTokens.Add(new EmailPreferenceToken { Email = Email, Token = "preference-token" });
            return Task.CompletedTask;
        });
        var client = await this.SignInAsync(Email);

        var response = await client.PostAsJsonAsync("/account/delete", new { password = UserPassword });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await this.QueryAsync(db => db.Users.AnyAsync(u => u.Id == userId))).ShouldBeFalse();
        (await this.QueryAsync(db => db.UserProfiles.CountAsync())).ShouldBe(0);
        var kept = await this.QueryAsync(db => db.Spotlogs.SingleAsync());
        kept.Email.ShouldBe(Email);
        kept.UserId.ShouldBeNull();
        (await this.QueryAsync(db => db.EmailContacts.SingleAsync())).Name.ShouldBe("Ann Observer");
        (await this.QueryAsync(db => db.RingSubscribers.SingleAsync())).Email.ShouldBe("bea@example.test");
        (await this.QueryAsync(db => db.EmailPreferenceTokens.CountAsync())).ShouldBe(0);
        this.Factory.EmailQueue.Enqueued.ShouldHaveSingleItem().To.ShouldBe(Email);
    }

    [Fact]
    public async Task The_administrator_has_no_account_to_delete()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            "/account/delete", new { password = FlatHolmGullsWebAppFactory.AdminPassword });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
