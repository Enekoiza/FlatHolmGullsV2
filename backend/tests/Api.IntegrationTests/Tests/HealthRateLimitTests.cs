namespace Api.IntegrationTests.Tests;

using System.Net;
using Api.IntegrationTests.Harness;
using Shouldly;
using Xunit;

/// <summary>
/// /health previously had no rate-limiting policy at all, and every request opened a pooled
/// MySQL connection — an unthrottled loop could exhaust the pool and degrade every other route.
/// </summary>
public sealed class HealthRateLimitTests : IntegrationTestBase
{
    private const int PermitLimit = 30; // RateLimiting.cs's own default for the Health policy.

    public HealthRateLimitTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Repeated_health_checks_from_the_same_ip_are_rate_limited()
    {
        var client = this.CreateClient();
        // See LoginRateLimitTests for why an isolated partition is needed.
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.78, 127.0.0.1");

        for (var i = 0; i < PermitLimit; i++)
        {
            var response = await client.GetAsync("/health");
            response.StatusCode.ShouldBeOneOf(HttpStatusCode.OK, HttpStatusCode.ServiceUnavailable);
        }

        var oneTooMany = await client.GetAsync("/health");

        oneTooMany.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }
}
