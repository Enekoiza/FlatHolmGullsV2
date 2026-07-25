namespace Api.IntegrationTests.Tests;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Api.IntegrationTests.Harness;
using Application.Features.Admin.Import;
using Shouldly;
using Xunit;

public sealed class ImportTests : IntegrationTestBase
{
    public ImportTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Import_reports_row_level_errors_for_bad_dates_blank_rings_and_duplicates()
    {
        const string csv = """
            RingNo,Date
            GJ100,15/13/2026
            ,01/01/2026
            GJ100,01/01/2026
            """;

        var client = await this.CreateAuthenticatedClientAsync();

        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes(csv));
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(fileContent, "file", "birds.csv");

        var mapping = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [ImportFields.MetalRing] = "RingNo",
            [ImportFields.Date] = "Date",
        });
        form.Add(new StringContent(mapping), "mapping");

        var response = await client.PostAsync("/admin/import/commit", form);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportBirdsResponse>();

        result!.Inserted.ShouldBe(1);
        result.Skipped.ShouldBe(2);
        result.Errors.Count.ShouldBe(3);
        result.Errors.ShouldContain(e => e.Row == 2 && e.Message.Contains("date", StringComparison.OrdinalIgnoreCase));
        result.Errors.ShouldContain(e => e.Row == 3 && e.Message.Contains("blank", StringComparison.OrdinalIgnoreCase));
        result.Errors.ShouldContain(e => e.Row == 4 && e.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase));
    }
}
