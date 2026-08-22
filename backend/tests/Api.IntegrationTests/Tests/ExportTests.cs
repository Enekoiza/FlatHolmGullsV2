namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Shouldly;
using Xunit;

public sealed class ExportTests : IntegrationTestBase
{
    public ExportTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Export_neutralises_a_formula_leading_email_so_it_cant_execute_as_a_spreadsheet_formula()
    {
        var now = this.Factory.Clock.UtcNow;
        const string maliciousEmail = "=cmd|'/c calc'!A1";

        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird("GJCSV1", "F:C01", "Orange", ts: now.AddDays(-10)));
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting("GJCSV1", ts: now.AddDays(-5), email: maliciousEmail));
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var since = now.AddDays(-30).ToString("yyyy-MM-dd");

        var response = await client.GetAsync($"/admin/export?since={since}&format=csv");

        response.EnsureSuccessStatusCode();
        var csv = await response.Content.ReadAsStringAsync();

        csv.ShouldNotContain("," + maliciousEmail);
        csv.ShouldContain("'" + maliciousEmail);
    }

    [Fact]
    public async Task Export_does_not_neutralise_a_plain_negative_coordinate()
    {
        // '-' is also the leading character of every negative number — most British longitudes
        // — so the formula-neutralisation must not quote a plain signed number, or the export
        // (and a re-import of it) sees corrupted text instead of a coordinate.
        var now = this.Factory.Clock.UtcNow;

        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird("GJCSV2", "F:C02", "Orange", ts: now.AddDays(-10)));
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting("GJCSV2", ts: now.AddDays(-5)));
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var since = now.AddDays(-30).ToString("yyyy-MM-dd");

        var response = await client.GetAsync($"/admin/export?since={since}&format=csv");

        response.EnsureSuccessStatusCode();
        var csv = await response.Content.ReadAsStringAsync();

        // Longitude round-trips through the decimal(9,6) column as "-3.130000".
        csv.ShouldContain(",-3.130000,");
        csv.ShouldNotContain("'-3.13");
    }

    [Fact]
    public async Task Export_over_the_configured_cap_returns_400_export_too_large()
    {
        // One bird's own "N" row plus one "S" row per sighting since the cutoff — two birds each
        // with a sighting is 4 rows total, over a cap of 1.
        this.Factory.ExportOptions.MaxBirdsCsvRows = 1;
        var now = this.Factory.Clock.UtcNow;

        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird("GJCAP01", "F:CAP1", "Orange", ts: now.AddDays(-10)));
            db.Birds.Add(SeedData.Bird("GJCAP02", "F:CAP2", "Orange", ts: now.AddDays(-10)));
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting("GJCAP01", ts: now.AddDays(-5)));
            db.Spotlogs.Add(SeedData.Sighting("GJCAP02", ts: now.AddDays(-5)));
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var since = now.AddDays(-30).ToString("yyyy-MM-dd");

        var response = await client.GetAsync($"/admin/export?since={since}&format=csv");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("export_too_large");
    }

    [Fact]
    public async Task Export_within_the_csv_cap_but_over_the_lower_xlsx_cap_fails_only_as_xlsx()
    {
        // Pins MaxBirdsCsvRows/MaxBirdsXlsxRows to the right fields — nothing else would catch
        // the two caps being swapped, since both are exercised by the same handler.
        this.Factory.ExportOptions.MaxBirdsCsvRows = 4;
        this.Factory.ExportOptions.MaxBirdsXlsxRows = 1;
        var now = this.Factory.Clock.UtcNow;

        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird("GJCAP03", "F:CAP3", "Orange", ts: now.AddDays(-10)));
            db.Birds.Add(SeedData.Bird("GJCAP04", "F:CAP4", "Orange", ts: now.AddDays(-10)));
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting("GJCAP03", ts: now.AddDays(-5)));
            db.Spotlogs.Add(SeedData.Sighting("GJCAP04", ts: now.AddDays(-5)));
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var since = now.AddDays(-30).ToString("yyyy-MM-dd");

        var csvResponse = await client.GetAsync($"/admin/export?since={since}&format=csv");
        csvResponse.StatusCode.ShouldBe(HttpStatusCode.OK);

        var xlsxResponse = await client.GetAsync($"/admin/export?since={since}&format=xlsx");
        xlsxResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await xlsxResponse.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("export_too_large");
    }
}
