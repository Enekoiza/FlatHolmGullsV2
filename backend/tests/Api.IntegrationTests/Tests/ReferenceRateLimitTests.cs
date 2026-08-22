namespace Api.IntegrationTests.Tests;

using System.Net;
using Api.IntegrationTests.Harness;
using Shouldly;
using Xunit;

/// <summary>
/// /reference and /ring-colours previously had no rate-limiting policy at all, despite being
/// anonymous routes like every other one in this app.
/// </summary>
public sealed class ReferenceRateLimitTests : IntegrationTestBase
{
    private const int PermitLimit = 50; // Set via RateLimiting__Reference__PermitLimit in the test factory.

    public ReferenceRateLimitTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Repeated_reference_requests_from_the_same_ip_are_rate_limited()
    {
        var client = this.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.79, 127.0.0.1");

        for (var i = 0; i < PermitLimit; i++)
        {
            var response = await client.GetAsync("/reference");
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var oneTooMany = await client.GetAsync("/reference");

        oneTooMany.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    [Fact]
    public async Task Ring_colours_shares_the_reference_policy_bucket()
    {
        var client = this.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.80, 127.0.0.1");

        for (var i = 0; i < PermitLimit; i++)
        {
            var response = await client.GetAsync("/ring-colours");
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var oneTooMany = await client.GetAsync("/reference");

        oneTooMany.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }
}
