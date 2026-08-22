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

    [Fact]
    public async Task Export_with_since_only_includes_visitors_on_or_after_that_date()
    {
        await this.SeedAsync(db =>
        {
            db.Visitors.Add(new Visitor
            {
                Ip = "203.0.113.1",
                Ts = new DateTime(2025, 12, 31, 23, 59, 0, DateTimeKind.Utc),
                IsMobile = false,
                IsDataSubmitted = false,
                IsPhotoSubmitted = false,
                IsEmailSubmitted = false,
            });
            db.Visitors.Add(new Visitor
            {
                Ip = "203.0.113.2",
                Ts = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                IsMobile = false,
                IsDataSubmitted = false,
                IsPhotoSubmitted = false,
                IsEmailSubmitted = false,
            });
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("/admin/export/visitors?format=csv&since=2026-01-01");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var csv = await response.Content.ReadAsStringAsync();
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        lines.Length.ShouldBe(2);
        lines[1].ShouldContain("203.0.113.2");
    }

    [Fact]
    public async Task Export_with_an_unparseable_since_returns_400()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("/admin/export/visitors?format=csv&since=not-a-date");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Export_with_a_uk_formatted_since_returns_400_rather_than_silently_misparsing_it()
    {
        // yyyy-MM-dd is the only format this endpoint accepts (the error message says so) — a
        // UK-style "01/02/2026" must be rejected outright, not silently read as 2 January instead
        // of 1 February.
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("/admin/export/visitors?format=csv&since=01/02/2026");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}
