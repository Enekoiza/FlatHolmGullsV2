namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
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

    [Fact]
    public async Task Export_with_since_during_bst_uses_the_uk_local_cutoff_not_utc_midnight()
    {
        // 2026-07-01 00:00 UK time (BST, UTC+1) is 2026-06-30 23:00 UTC — a visitor recorded at
        // 23:30 UTC on the 30th is therefore already "on or after 1 July" in the UK, even though
        // it's still 30 June in UTC. Comparing the cutoff as UTC midnight instead would exclude
        // this row.
        await this.SeedAsync(db =>
        {
            db.Visitors.Add(new Visitor
            {
                Ip = "203.0.113.3",
                Ts = new DateTime(2026, 6, 30, 23, 30, 0, DateTimeKind.Utc),
                IsMobile = false,
                IsDataSubmitted = false,
                IsPhotoSubmitted = false,
                IsEmailSubmitted = false,
            });
            db.Visitors.Add(new Visitor
            {
                Ip = "203.0.113.4",
                Ts = new DateTime(2026, 6, 30, 22, 0, 0, DateTimeKind.Utc),
                IsMobile = false,
                IsDataSubmitted = false,
                IsPhotoSubmitted = false,
                IsEmailSubmitted = false,
            });
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("/admin/export/visitors?format=csv&since=2026-07-01");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var csv = await response.Content.ReadAsStringAsync();
        var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        lines.Length.ShouldBe(2);
        lines[1].ShouldContain("203.0.113.3");
    }

    [Fact]
    public async Task Export_over_the_configured_cap_returns_400_export_too_large()
    {
        this.Factory.ExportOptions.MaxCsvRows = 1;
        await this.SeedAsync(db =>
        {
            db.Visitors.Add(new Visitor
            {
                Ip = "203.0.113.10",
                Ts = this.Factory.Clock.UtcNow,
                IsMobile = false,
                IsDataSubmitted = false,
                IsPhotoSubmitted = false,
                IsEmailSubmitted = false,
            });
            db.Visitors.Add(new Visitor
            {
                Ip = "203.0.113.11",
                Ts = this.Factory.Clock.UtcNow,
                IsMobile = false,
                IsDataSubmitted = false,
                IsPhotoSubmitted = false,
                IsEmailSubmitted = false,
            });
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("/admin/export/visitors?format=csv");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("export_too_large");
    }

    [Fact]
    public async Task Export_within_the_csv_cap_but_over_the_lower_xlsx_cap_fails_only_as_xlsx()
    {
        this.Factory.ExportOptions.MaxCsvRows = 200_000;
        this.Factory.ExportOptions.MaxXlsxRows = 1;
        await this.SeedAsync(db =>
        {
            db.Visitors.Add(new Visitor
            {
                Ip = "203.0.113.20",
                Ts = this.Factory.Clock.UtcNow,
                IsMobile = false,
                IsDataSubmitted = false,
                IsPhotoSubmitted = false,
                IsEmailSubmitted = false,
            });
            db.Visitors.Add(new Visitor
            {
                Ip = "203.0.113.21",
                Ts = this.Factory.Clock.UtcNow,
                IsMobile = false,
                IsDataSubmitted = false,
                IsPhotoSubmitted = false,
                IsEmailSubmitted = false,
            });
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();

        var csvResponse = await client.GetAsync("/admin/export/visitors?format=csv");
        csvResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var xlsxResponse = await client.GetAsync("/admin/export/visitors?format=xlsx");
        xlsxResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await xlsxResponse.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("export_too_large");
    }
}
