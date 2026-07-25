namespace Api.IntegrationTests.Tests;

using System.Net;
using Api.IntegrationTests.Harness;
using Shouldly;
using Xunit;

public sealed class HealthTests : IntegrationTestBase
{
    public HealthTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Health_returns_ok_when_database_is_reachable()
    {
        var client = this.CreateClient();

        var response = await client.GetAsync("/health");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}
