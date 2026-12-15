namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.Endpoints;
using Api.IntegrationTests.Harness;
using Shouldly;
using Xunit;

/// <summary>The test factory sets RateLimiting:Login:PermitLimit to FlatHolmGullsWebAppFactory.LoginPermitLimit, so this doesn't need thousands of requests.</summary>
public sealed class LoginRateLimitTests : IntegrationTestBase
{
    private const int PermitLimit = FlatHolmGullsWebAppFactory.LoginPermitLimit;

    public LoginRateLimitTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Repeated_failed_logins_from_the_same_ip_are_rate_limited()
    {
        var client = this.CreateClient();
        // The rate limiter partitions by RemoteIpAddress, and that state isn't reset between
        // tests the way the database is — every other test's successful logins from the
        // default (unforwarded) partition would otherwise eat into this test's budget. A
        // distinct X-Forwarded-For value (relying on the ForwardLimit fix under test in
        // ForwardedHeadersTests) gives this test its own isolated bucket.
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "198.51.100.77, 127.0.0.1");
        var badLogin = new LoginRequest(FlatHolmGullsWebAppFactory.AdminUserName, "definitely-wrong");

        HttpResponseMessage? last = null;
        for (var i = 0; i < PermitLimit; i++)
        {
            last = await client.PostAsJsonAsync("/auth/login", badLogin);
            last.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var oneTooMany = await client.PostAsJsonAsync("/auth/login", badLogin);

        oneTooMany.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }
}
