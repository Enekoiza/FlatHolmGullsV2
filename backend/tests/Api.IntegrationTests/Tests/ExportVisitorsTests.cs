namespace Api.IntegrationTests.Tests;

using System.Net;
using Api.IntegrationTests.Harness;
using Domain.Entities;
using Shouldly;
using Xunit;

public sealed class ExportVisitorsTests : IntegrationTestBase
{
    public ExportVisitorsTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Export_returns_a_csv_row_per_visitor()
    {
        await this.SeedAsync(db =>
        {
            db.Visitors.Add(new Visitor
            {
                Ip = "203.0.113.5",
                Country = "United Kingdom",
                City = "Cardiff",
                Ts = this.Factory.Clock.UtcNow,
                IsMobile = true,
                IsDataSubmitted = true,
                IsPhotoSubmitted = false,
                IsEmailSubmitted = true,
            });
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("/admin/export/visitors?format=csv");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var csv = await response.Content.ReadAsStringAsync();
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        lines.Length.ShouldBe(2);
        lines[0].ShouldBe("IP,Country,City,When,Mobile,Data submitted,Photo submitted,Email submitted");
        lines[1].ShouldContain("203.0.113.5");
        lines[1].ShouldContain("Cardiff");
        lines[1].ShouldContain("Yes,Yes,No,Yes");
    }
}
