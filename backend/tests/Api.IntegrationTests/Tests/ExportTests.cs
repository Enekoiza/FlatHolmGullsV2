namespace Api.IntegrationTests.Tests;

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
}
