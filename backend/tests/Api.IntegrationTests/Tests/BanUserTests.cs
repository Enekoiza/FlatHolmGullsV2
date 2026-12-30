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

public sealed class BanUserTests : IntegrationTestBase
{
    private const string Email = "ann@example.test";

    public BanUserTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    private async Task<T> QueryAsync<T>(Func<FlatHolmGullsDbContext, Task<T>> query)
    {
        using var scope = this.Factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>());
    }

    private Task<HttpResponseMessage> LoginAsync() =>
        this.CreateClient().PostAsJsonAsync("/auth/login", new { emailOrUsername = Email, password = UserPassword });

    private async Task<JsonElement> UserAsync(HttpClient admin) =>
        (await admin.GetFromJsonAsync<JsonElement>("/admin/users")).EnumerateArray().Single();

    [Fact]
    public async Task Banning_blocks_sign_in_and_nothing_else()
    {
        var userId = await this.CreateUserAsync(Email);
        await this.SeedAsync(db =>
        {
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJ1234", Email = Email });
            return Task.CompletedTask;
        });
        var admin = await this.CreateAuthenticatedClientAsync();

        var response = await admin.PostAsJsonAsync($"/admin/users/{userId}/ban", new { reason = "Spam" });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await this.LoginAsync()).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var user = await this.UserAsync(admin);
        user.GetProperty("status").GetString().ShouldBe("banned");
        user.GetProperty("banReason").GetString().ShouldBe("Spam");
        (await this.QueryAsync(db => db.RingSubscribers.SingleAsync())).IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task Banning_discards_pending_links()
    {
        var userId = await this.CreateUserAsync(Email);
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
        var admin = await this.CreateAuthenticatedClientAsync();

        var response = await admin.PostAsJsonAsync($"/admin/users/{userId}/ban", new { });

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await this.QueryAsync(db => db.AccountTokens.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task A_banned_email_can_still_send_a_sighting_without_signing_in()
    {
        var userId = await this.CreateUserAsync(Email);
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJ1234", "J64", "Orange"));
            return Task.CompletedTask;
        });
        var admin = await this.CreateAuthenticatedClientAsync();
        await admin.PostAsJsonAsync($"/admin/users/{userId}/ban", new { });
        var form = new MultipartFormDataContent
        {
            { new StringContent("J64"), "ColourRingCode" },
            { new StringContent("Orange"), "RingColour" },
            { new StringContent("Alive"), "Status" },
            { new StringContent("HerringGull"), "Species" },
            { new StringContent("2026-01-10"), "Date" },
            { new StringContent("51.38"), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
            { new StringContent(Email), "Email" },
        };

        var response = await this.CreateClient().PostAsync("/sightings", form);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Unbanning_restores_sign_in_but_not_the_old_sessions()
    {
        var userId = await this.CreateUserAsync(Email);
        var earlier = await this.SignInAsync(Email);
        var admin = await this.CreateAuthenticatedClientAsync();
        await admin.PostAsJsonAsync($"/admin/users/{userId}/ban", new { });

        var response = await admin.PostAsync($"/admin/users/{userId}/unban", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await this.LoginAsync()).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await earlier.GetAsync("/account")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Deleting_removes_the_account_even_when_banned()
    {
        var userId = await this.CreateUserAsync(Email);
        var admin = await this.CreateAuthenticatedClientAsync();
        await admin.PostAsJsonAsync($"/admin/users/{userId}/ban", new { });

        var response = await admin.DeleteAsync($"/admin/users/{userId}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await this.QueryAsync(db => db.Users.AnyAsync(u => u.Id == userId))).ShouldBeFalse();
    }

    [Fact]
    public async Task The_administrator_cannot_be_banned_or_deleted()
    {
        var adminId = await this.QueryAsync(db => db.Users
            .Where(u => u.UserName == FlatHolmGullsWebAppFactory.AdminUserName)
            .Select(u => u.Id)
            .SingleAsync());
        var admin = await this.CreateAuthenticatedClientAsync();

        var ban = await admin.PostAsJsonAsync($"/admin/users/{adminId}/ban", new { });
        var delete = await admin.DeleteAsync($"/admin/users/{adminId}");

        ban.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        delete.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ban.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString()
            .ShouldBe("account_not_found");
    }
}
