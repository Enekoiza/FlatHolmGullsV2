namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using ClosedXML.Excel;
using Domain.Entities;
using Shouldly;
using Xunit;

/// <summary>
/// One document for several birds at once, offered after a group of sightings is saved. Like the
/// single-bird download it is public, so the metal ring must not appear anywhere in it.
/// </summary>
public sealed class BirdBatchDocumentTests : IntegrationTestBase
{
    public BirdBatchDocumentTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Excel_lists_every_requested_bird_in_the_requested_order()
    {
        var (first, second) = await this.SeedTwoBirdsAsync("GJMANY01", "GJMANY02");

        var response = await this.CreateClient().GetAsync(Url("xlsx", second.PublicId, first.PublicId));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var workbook = await ReadWorkbookAsync(response);
        workbook.Worksheets.Count.ShouldBe(1);
        var rows = Rows(workbook);
        rows[0].Take(5).ShouldBe(["Record_Type", "Ring", "Specie", "Sex", "Date"]);
        // Each bird: its ringing row, then its sightings.
        rows.Skip(1).Select(r => $"{r[0]} {r[1]}").ShouldBe(
        [
            "N Orange F:M02", "S Orange F:M02",
            "N Orange F:M01", "S Orange F:M01", "S Orange F:M01",
        ]);
    }

    [Fact]
    public async Task Neither_the_cells_nor_the_file_name_contain_a_metal_ring()
    {
        var (first, second) = await this.SeedTwoBirdsAsync("GJMANY11", "GJMANY12");

        var response = await this.CreateClient().GetAsync(Url("xlsx", first.PublicId, second.PublicId));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        FileName(response).ShouldBe("Gulls-Data.xlsx");
        using var workbook = await ReadWorkbookAsync(response);
        var cells = Rows(workbook).SelectMany(r => r).ToList();
        cells.ShouldNotContain(c => c.Contains(first.MetalRing) || c.Contains(second.MetalRing));
    }

    [Fact]
    public async Task A_repeated_id_is_listed_once()
    {
        var (first, _) = await this.SeedTwoBirdsAsync("GJMANY21", "GJMANY22");

        var response = await this.CreateClient().GetAsync(Url("xlsx", first.PublicId, first.PublicId));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var workbook = await ReadWorkbookAsync(response);
        Rows(workbook).Count(r => r[0] == "N").ShouldBe(1);
    }

    [Fact]
    public async Task An_unknown_id_returns_bird_not_found()
    {
        var (first, _) = await this.SeedTwoBirdsAsync("GJMANY31", "GJMANY32");

        var response = await this.CreateClient().GetAsync(Url("xlsx", first.PublicId, "0000000000000000"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("code").GetString().ShouldBe("bird_not_found");
    }

    [Fact]
    public async Task No_ids_are_rejected()
    {
        var response = await this.CreateClient().GetAsync("/birds/documents?format=xlsx");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task More_than_50_ids_are_rejected()
    {
        var ids = Enumerable.Range(1, 51).Select(i => i.ToString("x16")).ToArray();

        var response = await this.CreateClient().GetAsync(Url("xlsx", ids));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Pdf_is_downloaded_under_a_neutral_name()
    {
        var (first, second) = await this.SeedTwoBirdsAsync("GJMANY41", "GJMANY42");

        var response = await this.CreateClient().GetAsync(Url("pdf", first.PublicId, second.PublicId));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/pdf");
        FileName(response).ShouldBe("Gulls-Data.pdf");
    }

    [Fact]
    public async Task Pdf_has_a_cover_and_starts_each_bird_on_a_new_page()
    {
        var (first, second) = await this.SeedTwoBirdsAsync("GJMANY51", "GJMANY52");

        var response = await this.CreateClient().GetAsync(Url("pdf", first.PublicId, second.PublicId));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        // The text is compressed inside the file, but each page is declared in the open.
        var raw = Encoding.Latin1.GetString(await response.Content.ReadAsByteArrayAsync());
        Regex.Count(raw, @"/Type\s*/Page(?![s\w])").ShouldBe(3);
    }

    private static string Url(string format, params string[] publicIds) =>
        $"/birds/documents?format={format}&{string.Join('&', publicIds.Select(id => $"publicId={id}"))}";

    private static string? FileName(HttpResponseMessage response) =>
        response.Content.Headers.ContentDisposition?.FileName?.Trim('"');

    private static async Task<XLWorkbook> ReadWorkbookAsync(HttpResponseMessage response) =>
        new(new MemoryStream(await response.Content.ReadAsByteArrayAsync()));

    private static List<List<string>> Rows(XLWorkbook workbook) =>
        workbook.Worksheet(1).RowsUsed()
            .Select(row => Enumerable.Range(1, 12).Select(c => row.Cell(c).GetString()).ToList())
            .ToList();

    /// <summary>The first bird has two sightings and the second has one.</summary>
    private async Task<(BirdBto First, BirdBto Second)> SeedTwoBirdsAsync(string firstRing, string secondRing)
    {
        var suffix = firstRing[^2..];
        var first = SeedData.Bird(firstRing, "F:M01", "Orange");
        var second = SeedData.Bird(secondRing, "F:M02", "Orange");

        await this.SeedAsync(async db =>
        {
            db.Birds.AddRange(first, second);
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting(firstRing, ts: new DateTime(2026, 2, 1, 0, 0, 0, DateTimeKind.Utc)));
            db.Spotlogs.Add(SeedData.Sighting(firstRing, ts: new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc)));
            db.Spotlogs.Add(SeedData.Sighting(secondRing, ts: new DateTime(2026, 4, 1, 0, 0, 0, DateTimeKind.Utc)));
        });

        return (first, second);
    }
}
