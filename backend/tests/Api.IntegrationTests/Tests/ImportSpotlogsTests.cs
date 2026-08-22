namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Api.IntegrationTests.Fakes;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Admin.Import;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

/// <summary>
/// Bulk-imports sightings from a spreadsheet: unlike the gulls import (which creates new
/// birdbto rows), each row here must resolve to an *existing* bird via its colour ring, and a
/// successful import can flip the bird's Alive flag if the imported sighting is the most recent.
/// </summary>
public sealed class ImportSpotlogsTests : IntegrationTestBase
{
    public ImportSpotlogsTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    private static Dictionary<string, string> DefaultMapping() => new()
    {
        [SpotlogImportFields.ColourRingCode] = "ColourRingCode",
        [SpotlogImportFields.RingColour] = "RingColour",
        [SpotlogImportFields.Ts] = "Ts",
        [SpotlogImportFields.Latitude] = "Latitude",
        [SpotlogImportFields.Longitude] = "Longitude",
        [SpotlogImportFields.IsAlive] = "IsAlive",
        [SpotlogImportFields.Email] = "Email",
        [SpotlogImportFields.ObserverName] = "Name",
        [SpotlogImportFields.Age] = "Age",
        [SpotlogImportFields.Notes] = "Notes",
    };

    private async Task<HttpResponseMessage> CommitAsync(string csv, Dictionary<string, string>? mapping = null)
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes(csv));
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(fileContent, "file", "sightings.csv");
        form.Add(new StringContent(JsonSerializer.Serialize(mapping ?? DefaultMapping())), "mapping");

        return await client.PostAsync("/admin/import/spotlogs/commit", form);
    }

    [Fact]
    public async Task Import_reports_row_level_errors_and_inserts_the_valid_rows()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS101", colourRingCode: "S01", colourRingColour: "White"));
            return Task.CompletedTask;
        });

        const string csv = """
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Age,Notes
            S01,White,10/01/2026,51.38,-3.13,Alive,,, valid row
            S99,White,10/01/2026,51.38,-3.13,Alive,,,unknown ring
            S01,White,15/13/2026,51.38,-3.13,Alive,,,bad date
            S01,White,10/01/2026,999,-3.13,Alive,,,bad latitude
            S01,White,10/01/2026,51.38,-3.13,Maybe,,,bad status
            """;

        var response = await this.CommitAsync(csv);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportSpotlogsResponse>();

        result!.Inserted.ShouldBe(1);
        result.Skipped.ShouldBe(4);
        result.Errors.Count.ShouldBe(4);
        result.Errors.ShouldContain(e => e.Row == 3 && e.Message.Contains("ring", StringComparison.OrdinalIgnoreCase));
        result.Errors.ShouldContain(e => e.Row == 4 && e.Message.Contains("date", StringComparison.OrdinalIgnoreCase));
        result.Errors.ShouldContain(e => e.Row == 5 && e.Message.Contains("Latitude", StringComparison.OrdinalIgnoreCase));
        result.Errors.ShouldContain(e => e.Row == 6 && e.Message.Contains("status", StringComparison.OrdinalIgnoreCase));

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var spotlog = await dbContext.Spotlogs.AsNoTracking().SingleAsync(s => s.MetalRing == "GJS101");
        spotlog.PlaceName.ShouldBe(FakeReverseGeocoder.PlaceName);
        spotlog.IsAlive.ShouldBeTrue();
    }

    [Fact]
    public async Task Resolving_a_reused_colour_ring_matches_the_most_recently_ringed_bird()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS102OLD", colourRingCode: "S02", colourRingColour: "White", ts: new DateTime(2018, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            db.Birds.Add(SeedData.Bird(metalRing: "GJS102NEW", colourRingCode: "S02", colourRingColour: "White", ts: new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            return Task.CompletedTask;
        });

        const string csv = """
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Age,Notes
            S02,White,10/01/2026,51.38,-3.13,Alive,,,
            """;

        (await this.CommitAsync(csv)).EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var spotlog = await dbContext.Spotlogs.AsNoTracking().SingleAsync(s => s.MetalRing!.StartsWith("GJS102"));
        spotlog.MetalRing.ShouldBe("GJS102NEW");
    }

    [Fact]
    public async Task The_ring_colour_match_is_case_insensitive()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS103", colourRingCode: "S03", colourRingColour: "White"));
            return Task.CompletedTask;
        });

        const string csv = """
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Age,Notes
            S03,white,10/01/2026,51.38,-3.13,Alive,,,
            """;

        var response = await this.CommitAsync(csv);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportSpotlogsResponse>();
        result!.Inserted.ShouldBe(1);
    }

    /// <summary>
    /// This resolution runs against a pre-fetched in-memory list of birds (see ResolveBird),
    /// unlike the public submit/lookup paths which run the same match as SQL under the table's
    /// case-insensitive collation — so it needs its own explicit case-insensitivity, on both the
    /// "F:" scheme prefix and the code itself. Reproduces a real uploaded file that had "f:931"
    /// where the stored code was "F:931".
    /// </summary>
    [Theory]
    [InlineData("F:931")]
    [InlineData("f:931")]
    [InlineData("931")]
    [InlineData("F:931", "blue")]
    public async Task The_colour_ring_code_match_is_case_insensitive(string uploadedCode, string uploadedColour = "Blue")
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS108", colourRingCode: "F:931", colourRingColour: "Blue"));
            return Task.CompletedTask;
        });

        var csv = $"""
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Age,Notes
            {uploadedCode},{uploadedColour},10/01/2026,51.38,-3.13,Alive,,,
            """;

        var response = await this.CommitAsync(csv);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportSpotlogsResponse>();
        result!.Inserted.ShouldBe(1);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await dbContext.Spotlogs.AnyAsync(s => s.MetalRing == "GJS108")).ShouldBeTrue();
    }

    [Fact]
    public async Task Importing_a_more_recent_dead_sighting_marks_the_bird_dead()
    {
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS104", colourRingCode: "S04", colourRingColour: "White", alive: true));
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting("GJS104", ts: new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc), isAlive: true));
        });

        const string csv = """
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Age,Notes
            S04,White,15/06/2026,51.38,-3.13,Dead,,,found dead
            """;

        (await this.CommitAsync(csv)).EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == "GJS104");
        bird.Alive.ShouldBeFalse();
    }

    [Fact]
    public async Task Importing_an_older_alive_sighting_does_not_override_a_more_recent_death()
    {
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS105", colourRingCode: "S05", colourRingColour: "White", alive: false));
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting("GJS105", ts: new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc), isAlive: false));
        });

        const string csv = """
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Age,Notes
            S05,White,01/01/2020,51.38,-3.13,Alive,,,old backdated record
            """;

        (await this.CommitAsync(csv)).EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == "GJS105");
        bird.Alive.ShouldBeFalse();
    }

    [Fact]
    public async Task Importing_a_row_with_email_and_name_pairs_them_in_the_contact_book()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS106", colourRingCode: "S06", colourRingColour: "White"));
            return Task.CompletedTask;
        });

        const string csv = """
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Name,Age,Notes
            S06,White,10/01/2026,51.38,-3.13,Alive,new-import-observer@example.test,Jane Observer,,
            """;

        (await this.CommitAsync(csv)).EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var contact = await dbContext.EmailContacts.AsNoTracking()
            .SingleAsync(e => e.Address == "new-import-observer@example.test");
        contact.Name.ShouldBe("Jane Observer");
    }

    [Fact]
    public async Task Importing_a_name_for_an_email_that_already_has_one_does_not_overwrite_it()
    {
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS107", colourRingCode: "S07", colourRingColour: "White"));
            db.EmailContacts.Add(new Domain.Entities.EmailContact { Address = "existing-observer@example.test", Name = "Original Name" });
            await db.SaveChangesAsync();
        });

        const string csv = """
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Name,Age,Notes
            S07,White,10/01/2026,51.38,-3.13,Alive,existing-observer@example.test,Different Name,,
            """;

        (await this.CommitAsync(csv)).EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var contact = await dbContext.EmailContacts.AsNoTracking()
            .SingleAsync(e => e.Address == "existing-observer@example.test");
        contact.Name.ShouldBe("Original Name");
    }

    [Fact]
    public async Task Importing_a_row_with_a_sighting_date_before_1900_is_skipped()
    {
        // A typo'd date (e.g. a transposed year) must not be silently imported — it would
        // corrupt the "most recent by Ts" ordering the reconciler relies on for this ring.
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS112", colourRingCode: "S12", colourRingColour: "White"));
            return Task.CompletedTask;
        });

        const string csv = """
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Age,Notes
            S12,White,10/01/0200,51.38,-3.13,Alive,,,typo year
            """;

        var response = await this.CommitAsync(csv);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportSpotlogsResponse>();
        result!.Inserted.ShouldBe(0);
        result.Skipped.ShouldBe(1);
        result.Errors.ShouldContain(e => e.Row == 2 && e.Message.Contains("date", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Importing_a_row_with_an_email_over_255_characters_imports_the_row_without_it()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS113", colourRingCode: "S13", colourRingColour: "White"));
            return Task.CompletedTask;
        });

        var longEmail = new string('a', 250) + "@x.com";
        var csv = $"""
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Age,Notes
            S13,White,10/01/2026,51.38,-3.13,Alive,{longEmail},,
            """;

        var response = await this.CommitAsync(csv);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportSpotlogsResponse>();
        result!.Inserted.ShouldBe(1);
        result.Errors.ShouldContain(e => e.Row == 2 && e.Message.Contains("Email", StringComparison.Ordinal));

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var spotlog = await dbContext.Spotlogs.AsNoTracking().SingleAsync(s => s.MetalRing == "GJS113");
        spotlog.Email.ShouldBeNull();
    }

    [Fact]
    public async Task Importing_rows_that_share_a_coordinate_only_geocodes_it_once()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS109", colourRingCode: "S09", colourRingColour: "White"));
            return Task.CompletedTask;
        });

        const string csv = """
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Age,Notes
            S09,White,10/01/2026,51.38,-3.13,Alive,,,first
            S09,White,11/01/2026,51.38,-3.13,Alive,,,same coordinate as row above
            S09,White,12/01/2026,51.40,-3.13,Alive,,,different coordinate
            """;

        var response = await this.CommitAsync(csv);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportSpotlogsResponse>();
        result!.Inserted.ShouldBe(3);

        // Two rows share (51.38, -3.13) exactly; the third is a distinct coordinate — only 2
        // geocoding calls should have been made, not 3.
        this.Factory.Geocoder.CallCount.ShouldBe(2);
    }

    [Fact]
    public async Task Importing_the_same_email_with_different_casing_pairs_both_rows_names_not_just_the_first()
    {
        // PairObserverNamesAsync compares emails in memory (not translated to SQL, unlike the
        // rest of this handler's matching), so it needs its own explicit case-insensitivity to
        // match the column's case-insensitive unique index — otherwise inserting both as
        // distinct rows trips that index and the whole batch's pairings are lost.
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS110", colourRingCode: "S10", colourRingColour: "White"));
            db.Birds.Add(SeedData.Bird(metalRing: "GJS111", colourRingCode: "S11", colourRingColour: "White"));
            return Task.CompletedTask;
        });

        const string csv = """
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Name,Age,Notes
            S10,White,10/01/2026,51.38,-3.13,Alive,Case@example.test,Jane Observer,,
            S11,White,10/01/2026,51.38,-3.13,Alive,case@example.test,Jane Observer,,
            """;

        var response = await this.CommitAsync(csv);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportSpotlogsResponse>();
        result!.Inserted.ShouldBe(2);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var contact = await dbContext.EmailContacts.AsNoTracking().SingleAsync(e => e.Address == "Case@example.test");
        contact.Name.ShouldBe("Jane Observer");
    }

    [Fact]
    public async Task Committing_without_a_token_returns_401()
    {
        var client = this.CreateClient();
        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent("ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive"u8.ToArray());
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(fileContent, "file", "sightings.csv");
        form.Add(new StringContent(JsonSerializer.Serialize(DefaultMapping())), "mapping");

        var response = await client.PostAsync("/admin/import/spotlogs/commit", form);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task The_template_endpoint_returns_a_file_with_no_data_rows()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("/admin/import/spotlogs/template?format=csv");

        response.EnsureSuccessStatusCode();
        var csv = await response.Content.ReadAsStringAsync();
        csv.Trim().Split('\n').Length.ShouldBe(1);
        csv.ShouldContain("Colour Ring Code");
    }

    [Fact]
    public async Task Re_uploading_the_downloaded_template_headers_auto_detects_every_required_field()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var template = await client.GetAsync("/admin/import/spotlogs/template?format=csv");
        template.EnsureSuccessStatusCode();
        var headerLine = (await template.Content.ReadAsStringAsync()).Trim();

        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(Encoding.UTF8.GetBytes(headerLine));
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        form.Add(fileContent, "file", "sightings.csv");

        var response = await client.PostAsync("/admin/import/spotlogs/preview", form);

        response.EnsureSuccessStatusCode();
        var preview = await response.Content.ReadFromJsonAsync<ImportPreviewResponse>();
        preview!.Fields.Where(f => f.Required).ShouldAllBe(f => f.DetectedColumn != null);
    }

    [Fact]
    public async Task A_row_duplicating_an_already_recorded_sighting_is_skipped()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS200", colourRingCode: "S20", colourRingColour: "White"));
            db.Spotlogs.Add(SeedData.Sighting("GJS200", ts: new DateTime(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc)));
            return Task.CompletedTask;
        });

        const string csv = """
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Age,Notes
            S20,White,10/01/2026,51.38,-3.13,Alive,,,already in the database
            """;

        var response = await this.CommitAsync(csv);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportSpotlogsResponse>();
        result!.Inserted.ShouldBe(0);
        result.Skipped.ShouldBe(1);
        result.Errors.ShouldContain(e => e.Row == 2 && e.Message.Contains("duplicat", StringComparison.OrdinalIgnoreCase));

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await dbContext.Spotlogs.CountAsync(s => s.MetalRing == "GJS200")).ShouldBe(1);
    }

    [Fact]
    public async Task Two_rows_in_the_same_file_reporting_the_same_bird_on_the_same_date_only_import_the_first()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS201", colourRingCode: "S21", colourRingColour: "White"));
            return Task.CompletedTask;
        });

        const string csv = """
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Age,Notes
            S21,White,10/01/2026,51.38,-3.13,Alive,,,first
            S21,White,10/01/2026,51.38,-3.13,Alive,,,second - a copy-paste duplicate
            """;

        var response = await this.CommitAsync(csv);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportSpotlogsResponse>();
        result!.Inserted.ShouldBe(1);
        result.Skipped.ShouldBe(1);
        result.Errors.ShouldContain(e => e.Row == 3 && e.Message.Contains("duplicat", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Mirrors RingCasingTests: legacy data can have spotlog.MetalRing differ only by case from
    /// birdbto.MetalRing. The existing-sighting query itself is case-insensitive (MySQL's _ci
    /// collation), but the in-memory HashSet re-matching afterwards must normalize casing itself
    /// or the duplicate silently slips through.
    /// </summary>
    [Fact]
    public async Task A_duplicate_is_still_caught_when_the_stored_spotlog_ring_casing_differs()
    {
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS203", colourRingCode: "S23", colourRingColour: "White"));
            await db.SaveChangesAsync();
            // Legacy row: same bird, but MetalRing stored in a different case than birdbto's.
            db.Spotlogs.Add(SeedData.Sighting("gjs203", ts: new DateTime(2026, 1, 10, 0, 0, 0, DateTimeKind.Utc)));
        });

        const string csv = """
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Age,Notes
            S23,White,10/01/2026,51.38,-3.13,Alive,,,
            """;

        var response = await this.CommitAsync(csv);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportSpotlogsResponse>();
        result!.Inserted.ShouldBe(0);
        result.Errors.ShouldContain(e => e.Row == 2 && e.Message.Contains("duplicat", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task The_same_bird_on_the_same_date_at_a_different_location_is_not_treated_as_a_duplicate()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS204", colourRingCode: "S24", colourRingColour: "White"));
            return Task.CompletedTask;
        });

        const string csv = """
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Age,Notes
            S24,White,10/01/2026,51.38,-3.13,Alive,,,morning
            S24,White,10/01/2026,51.40,-3.10,Alive,,,evening - different spot
            """;

        var response = await this.CommitAsync(csv);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportSpotlogsResponse>();
        result!.Inserted.ShouldBe(2);
    }

    [Fact]
    public async Task The_same_bird_on_two_different_dates_is_not_treated_as_a_duplicate()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS202", colourRingCode: "S22", colourRingColour: "White"));
            return Task.CompletedTask;
        });

        const string csv = """
            ColourRingCode,RingColour,Ts,Latitude,Longitude,IsAlive,Email,Age,Notes
            S22,White,10/01/2026,51.38,-3.13,Alive,,,
            S22,White,11/01/2026,51.38,-3.13,Alive,,,
            """;

        var response = await this.CommitAsync(csv);

        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<ImportSpotlogsResponse>();
        result!.Inserted.ShouldBe(2);
    }
}
