namespace Api.IntegrationTests.Tests;

using Api.IntegrationTests.Harness;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

/// <summary>
/// Behind two proxy hops, X-Forwarded-For arrives as "&lt;real client&gt;, &lt;inner proxy&gt;".
/// ForwardLimit 2 (not the default 1) lets RemoteIpAddress resolve to the real client.
/// </summary>
public sealed class ForwardedHeadersTests : IntegrationTestBase
{
    public ForwardedHeadersTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Visit_records_the_real_client_ip_not_the_reverse_proxys()
    {
        var client = this.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.42, 127.0.0.1");

        var response = await client.PostAsync("/visits", content: null);

        response.EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var visitor = await dbContext.Visitors.OrderByDescending(v => v.Id).FirstAsync();

        visitor.Ip.ShouldBe("203.0.113.42");
    }
}
