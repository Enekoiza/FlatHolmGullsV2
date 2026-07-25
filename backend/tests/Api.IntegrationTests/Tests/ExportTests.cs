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
}
