namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.Endpoints;
using Api.IntegrationTests.Harness;
using Application.Features.Auth.Login;
using Shouldly;
using Xunit;

public sealed class AuthTests : IntegrationTestBase
{
    public AuthTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Login_with_seeded_admin_credentials_returns_a_bearer_token()
    {
        var client = this.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(FlatHolmGullsWebAppFactory.AdminUserName, FlatHolmGullsWebAppFactory.AdminPassword));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        body!.AccessToken.ShouldNotBeNullOrWhiteSpace();
        body.TokenType.ShouldBe("Bearer");
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_401_with_invalid_credentials_code()
    {
        var client = this.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest(FlatHolmGullsWebAppFactory.AdminUserName, "not-the-password"));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("invalid_credentials");
    }

    [Fact]
    public async Task Login_with_a_username_that_does_not_exist_returns_401_with_invalid_credentials_code()
    {
        var client = this.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/auth/login",
            new LoginRequest("no-such-admin-account", "whatever"));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("invalid_credentials");
    }
}
