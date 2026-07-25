namespace Api.IntegrationTests.Tests;

using System.Net;
using Api.IntegrationTests.Harness;
using Shouldly;
using Xunit;

public sealed class AdminAuthorizationTests : IntegrationTestBase
{
    public AdminAuthorizationTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Overview_without_a_token_returns_401()
    {
        var client = this.CreateClient();

        var response = await client.GetAsync("/admin/overview");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Overview_with_a_valid_admin_token_returns_200()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("/admin/overview");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
