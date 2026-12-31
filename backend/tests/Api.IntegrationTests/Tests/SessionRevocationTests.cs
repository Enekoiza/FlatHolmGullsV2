namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Api.IntegrationTests.Harness;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

public sealed partial class SessionRevocationTests : IntegrationTestBase
{
    private const string Email = "ann@example.test";

    public SessionRevocationTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [GeneratedRegex("set-password#token=([0-9a-f]+)")]
    private static partial Regex TokenPattern();

    // A signed-in user is refused the admin area (403); a session that no longer counts is not
    // recognised at all (401).
    private static async Task<HttpStatusCode> ProbeAsync(HttpClient client) =>
        (await client.GetAsync("/admin/overview")).StatusCode;

    [Fact]
    public async Task A_banned_user_is_signed_out_on_the_next_request()
    {
        var userId = await this.CreateUserAsync(Email);
        var client = await this.SignInAsync(Email);
        (await ProbeAsync(client)).ShouldBe(HttpStatusCode.Forbidden);

        await this.SeedAsync(async db =>
            (await db.UserProfiles.FindAsync(userId))!.BannedTs = this.Factory.Clock.UtcNow);

        (await ProbeAsync(client)).ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_banned_user_cannot_sign_in()
    {
        var userId = await this.CreateUserAsync(Email);
        await this.SeedAsync(async db =>
            (await db.UserProfiles.FindAsync(userId))!.BannedTs = this.Factory.Clock.UtcNow);

        var response = await this.CreateClient().PostAsJsonAsync(
            "/auth/login", new { emailOrUsername = Email, password = UserPassword });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("code").GetString().ShouldBe("account_banned");
    }

    [Fact]
    public async Task A_deleted_account_is_signed_out()
    {
        var userId = await this.CreateUserAsync(Email);
        var client = await this.SignInAsync(Email);
        using (var scope = this.Factory.Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            await users.DeleteAsync((await users.FindByIdAsync(userId))!);
        }

        (await ProbeAsync(client)).ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Setting_a_new_password_revokes_earlier_sessions()
    {
        await this.CreateUserAsync(Email);
        var earlier = await this.SignInAsync(Email);

        await this.CreateClient().PostAsJsonAsync("/auth/forgot-password", new { email = Email });
        var token = TokenPattern().Match(this.Factory.EmailQueue.Enqueued.Single().Html).Groups[1].Value;
        var response = await this.CreateClient().PostAsJsonAsync(
            "/auth/set-password", new { token, password = "a brand new passphrase" });

        (await ProbeAsync(earlier)).ShouldBe(HttpStatusCode.Unauthorized);
        var session = await response.Content.ReadFromJsonAsync<JsonElement>();
        var fresh = this.CreateClient();
        fresh.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session.GetProperty("accessToken").GetString());
        (await ProbeAsync(fresh)).ShouldBe(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 30)]
    public async Task Keep_me_signed_in_extends_a_users_session_to_30_days(bool keepSignedIn, int days)
    {
        await this.CreateUserAsync(Email);

        var expires = await this.LoginExpiryAsync(Email, UserPassword, keepSignedIn);

        var lifetime = days > 0 ? TimeSpan.FromDays(days) : TimeSpan.FromMinutes(60);
        expires.ShouldBe(this.Factory.Clock.UtcNow + lifetime);
    }

    [Fact]
    public async Task The_administrator_cannot_extend_a_session()
    {
        var expires = await this.LoginExpiryAsync(
            FlatHolmGullsWebAppFactory.AdminUserName, FlatHolmGullsWebAppFactory.AdminPassword, keepSignedIn: true);

        expires.ShouldBe(this.Factory.Clock.UtcNow.AddMinutes(60));
    }

    private async Task<DateTime> LoginExpiryAsync(string emailOrUsername, string password, bool keepSignedIn)
    {
        var response = await this.CreateClient().PostAsJsonAsync(
            "/auth/login", new { emailOrUsername, password, keepSignedIn });
        var session = await response.Content.ReadFromJsonAsync<JsonElement>();
        return session.GetProperty("expiresAtUtc").GetDateTime().ToUniversalTime();
    }
}
