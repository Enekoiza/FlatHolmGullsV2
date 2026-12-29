namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Api.IntegrationTests.Harness;
using Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

public sealed partial class ForgotPasswordTests : IntegrationTestBase
{
    private const string Email = "ann@example.test";
    private const string NewPassword = "a brand new passphrase";

    public ForgotPasswordTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [GeneratedRegex("set-password#token=([0-9a-f]+)")]
    private static partial Regex TokenPattern();

    private Task<HttpResponseMessage> ForgotAsync(string email) =>
        this.CreateClient().PostAsJsonAsync("/auth/forgot-password", new { email });

    private Task<HttpResponseMessage> LoginAsync(string password) =>
        this.CreateClient().PostAsJsonAsync("/auth/login", new { emailOrUsername = Email, password });

    [Fact]
    public async Task Reset_reuses_the_flow_and_clears_a_lockout()
    {
        await this.CreateUserAsync(Email);
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await this.LoginAsync("wrong password here");
        }

        (await this.ForgotAsync(Email)).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var token = TokenPattern().Match(this.Factory.EmailQueue.Enqueued.ShouldHaveSingleItem().Html).Groups[1].Value;
        var reset = await this.CreateClient().PostAsJsonAsync("/auth/set-password", new { token, password = NewPassword });
        reset.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await this.LoginAsync(NewPassword)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await this.LoginAsync(UserPassword)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("nobody@example.test")]
    [InlineData("integration-admin@example.test")]
    public async Task Addresses_without_a_public_account_get_the_same_response_and_no_email(string email)
    {
        var response = await this.ForgotAsync(email);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        this.Factory.EmailQueue.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_banned_account_cannot_reset_its_password()
    {
        var userId = await this.CreateUserAsync(Email);
        await this.SeedAsync(async db =>
            (await db.UserProfiles.FindAsync(userId))!.BannedTs = this.Factory.Clock.UtcNow);

        var response = await this.ForgotAsync(Email);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        this.Factory.EmailQueue.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Repeated_requests_send_one_email_every_two_minutes()
    {
        await this.CreateUserAsync(Email);

        await this.ForgotAsync(Email);
        await this.ForgotAsync(Email);
        this.Factory.EmailQueue.Enqueued.Count.ShouldBe(1);

        this.Factory.Clock.UtcNow = this.Factory.Clock.UtcNow.AddMinutes(3);
        await this.ForgotAsync(Email);
        this.Factory.EmailQueue.Enqueued.Count.ShouldBe(2);
    }
}
