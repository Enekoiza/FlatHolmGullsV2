namespace Api.IntegrationTests.Tests;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Api.IntegrationTests.Harness;
using Application.Features.Admin.Import;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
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

    [Fact]
    public async Task Importing_a_bird_normalizes_its_metal_ring_and_colour_ring_code_to_upper_case()
    {
        const string csv = """
            RingNo,Date,LeftLeg
            gj200,01/01/2026,w:j64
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
            [ImportFields.LeftColourRing] = "LeftLeg",
        });
        form.Add(new StringContent(mapping), "mapping");

        var response = await client.PostAsync("/admin/import/commit", form);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportBirdsResponse>();
        result!.Inserted.ShouldBe(1);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == "GJ200");
        bird.MetalRing.ShouldBe("GJ200");
        bird.ColourRingCode.ShouldBe("J64");
        bird.ColourRingColour.ShouldBe("White");
    }

    [Fact]
    public async Task A_colour_ring_value_that_does_not_match_a_recognized_shape_is_left_blank_with_a_warning()
    {
        const string csv = """
            RingNo,Date,LeftLeg
            GJ201,01/01/2026,W:not-a-ring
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
            [ImportFields.LeftColourRing] = "LeftLeg",
        });
        form.Add(new StringContent(mapping), "mapping");

        var response = await client.PostAsync("/admin/import/commit", form);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportBirdsResponse>();
        result!.Inserted.ShouldBe(1);
        result.Errors.ShouldContain(e => e.Row == 2 && e.Message.Contains("recognized", StringComparison.OrdinalIgnoreCase));

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == "GJ201");
        bird.ColourRingCode.ShouldBeNull();
        bird.ColourRingColour.ShouldBeNull();
    }

    [Theory]
    [InlineData("-")]
    [InlineData("N/A")]
    [InlineData("none")]
    [InlineData("unringed")]
    public async Task A_hand_written_no_ring_convention_is_left_blank_without_a_warning(string sentinel)
    {
        var csv = $"""
            RingNo,Date,LeftLeg
            GJ202,01/01/2026,{sentinel}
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
            [ImportFields.LeftColourRing] = "LeftLeg",
        });
        form.Add(new StringContent(mapping), "mapping");

        var response = await client.PostAsync("/admin/import/commit", form);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportBirdsResponse>();
        result!.Inserted.ShouldBe(1);
        result.Errors.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_colour_ring_value_with_a_scheme_prefix_inside_parentheses_is_recognized()
    {
        const string csv = """
            RingNo,Date,LeftLeg
            GJ203,01/01/2026,W(F:J64)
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
            [ImportFields.LeftColourRing] = "LeftLeg",
        });
        form.Add(new StringContent(mapping), "mapping");

        var response = await client.PostAsync("/admin/import/commit", form);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportBirdsResponse>();
        result!.Inserted.ShouldBe(1);
        result.Errors.ShouldBeEmpty();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == "GJ203");
        bird.ColourRingCode.ShouldBe("J64");
        bird.ColourRingColour.ShouldBe("White");
    }
}
