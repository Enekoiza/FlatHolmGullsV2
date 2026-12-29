namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Api.IntegrationTests.Harness;
using Shouldly;
using Xunit;

public sealed partial class SetPasswordTests : IntegrationTestBase
{
    private const string Email = "new@example.test";
    private const string Password = "correct horse battery";

    public SetPasswordTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [GeneratedRegex("set-password#token=([0-9a-f]+)")]
    private static partial Regex TokenPattern();

    private async Task<string> RegisterAsync()
    {
        this.Factory.EmailQueue.Enqueued.Clear();
        var response = await this.CreateClient().PostAsJsonAsync(
            "/auth/register", new { firstName = "Ann", surname = "Observer", email = Email });
        response.EnsureSuccessStatusCode();
        return TokenPattern().Match(this.Factory.EmailQueue.Enqueued.Single().Html).Groups[1].Value;
    }

    private Task<HttpResponseMessage> SetPasswordAsync(string token, string password = Password) =>
        this.CreateClient().PostAsJsonAsync("/auth/set-password", new { token, password });

    private Task<HttpResponseMessage> LoginAsync(string password = Password) =>
        this.CreateClient().PostAsJsonAsync("/auth/login", new { emailOrUsername = Email, password });

    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task Saving_the_password_confirms_the_account_and_signs_in()
    {
        var token = await this.RegisterAsync();
        (await this.LoginAsync()).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var response = await this.SetPasswordAsync(token);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var session = await JsonAsync(response);
        session.GetProperty("accessToken").GetString().ShouldNotBeNullOrEmpty();
        session.GetProperty("role").GetString().ShouldBe("user");
        session.GetProperty("firstName").GetString().ShouldBe("Ann");
        session.GetProperty("surname").GetString().ShouldBe("Observer");
        session.GetProperty("email").GetString().ShouldBe(Email);
        (await this.LoginAsync()).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_link_works_only_once()
    {
        var token = await this.RegisterAsync();
        await this.SetPasswordAsync(token);

        var response = await this.SetPasswordAsync(token, "another long password");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(response)).GetProperty("code").GetString().ShouldBe("invalid_token");
        (await this.LoginAsync()).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task An_expired_link_is_rejected()
    {
        var token = await this.RegisterAsync();
        this.Factory.Clock.UtcNow = this.Factory.Clock.UtcNow.AddHours(25);

        var response = await this.SetPasswordAsync(token);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(response)).GetProperty("code").GetString().ShouldBe("invalid_token");
    }

    [Fact]
    public async Task Asking_again_replaces_the_earlier_link()
    {
        var first = await this.RegisterAsync();
        this.Factory.Clock.UtcNow = this.Factory.Clock.UtcNow.AddMinutes(3);
        var second = await this.RegisterAsync();

        (await this.SetPasswordAsync(first)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await this.SetPasswordAsync(second)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_password_under_12_characters_is_rejected_and_the_link_survives()
    {
        var token = await this.RegisterAsync();

        var response = await this.SetPasswordAsync(token, "elevenchars");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await JsonAsync(response)).GetProperty("code").GetString().ShouldBe("validation_failed");
        (await this.SetPasswordAsync(token, "twelve chars")).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task The_administrator_signs_in_with_the_admin_role()
    {
        var response = await this.CreateClient().PostAsJsonAsync("/auth/login", new
        {
            emailOrUsername = FlatHolmGullsWebAppFactory.AdminUserName,
            password = FlatHolmGullsWebAppFactory.AdminPassword,
        });

        (await JsonAsync(response)).GetProperty("role").GetString().ShouldBe("admin");
    }
}
