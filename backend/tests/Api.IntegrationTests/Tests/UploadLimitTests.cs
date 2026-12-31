namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Shouldly;
using Xunit;

/// <summary>
/// The test factory sets Upload:MaxFileCount=3 / MaxFileSizeBytes=2000, so the multipart body
/// length limit (FormOptions, kept in sync with Kestrel's MaxRequestBodySize in Program.cs) is
/// (3+1)*2000 = 8000 bytes — small enough to exceed without megabytes of test data.
/// </summary>
public sealed class UploadLimitTests : IntegrationTestBase
{
    private const string InvalidExcelMessage =
        "The Excel file is invalid. Open it in Excel, save a new copy as .xlsx and try again.";

    public UploadLimitTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task A_multipart_body_exceeding_the_configured_limit_returns_400_not_500()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJUPLOAD1", "F:U01", "Orange"));
            return Task.CompletedTask;
        });

        var client = this.CreateClient();
        var form = new MultipartFormDataContent
        {
            { new StringContent("F:U01"), "ColourRingCode" },
            { new StringContent("Orange"), "RingColour" },
            { new StringContent("Alive"), "Status" },
            { new StringContent("HerringGull"), "Species" },
            { new StringContent("2026-01-10"), "Date" },
            { new StringContent("51.38"), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
        };

        // One oversized photo — well past the 8000-byte multipart limit configured above.
        var oversizedPhoto = new byte[20_000];
        byte[] jpegMagic = [0xFF, 0xD8, 0xFF, 0xE0];
        Array.Copy(jpegMagic, oversizedPhoto, jpegMagic.Length);
        var photoContent = new ByteArrayContent(oversizedPhoto);
        photoContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(photoContent, "Photos", "big.jpg");

        var response = await client.PostAsync("/sightings", form);

        // The multipart form-body limit is what actually fires here (MultipartReader throws
        // InvalidDataException, not the transport-level BadHttpRequestException a real Kestrel
        // listener would raise for an oversized connection — TestServer has no real socket to
        // enforce that against). Either way, this must be a handled 400, never a bare 500.
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("malformed_request");
    }

    [Fact]
    public async Task Too_many_small_files_under_the_byte_limit_still_returns_400_not_500()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJUPLOAD2", "F:U02", "Orange"));
            return Task.CompletedTask;
        });

        var client = this.CreateClient();
        var form = new MultipartFormDataContent
        {
            { new StringContent("F:U02"), "ColourRingCode" },
            { new StringContent("Orange"), "RingColour" },
            { new StringContent("Alive"), "Status" },
            { new StringContent("HerringGull"), "Species" },
            { new StringContent("2026-01-10"), "Date" },
            { new StringContent("51.38"), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
        };

        // 4 tiny photos — each well under the 2000-byte-per-file limit (so the multipart body
        // size cap never trips), but one more than the configured MaxFileCount of 3. This must
        // be rejected on count alone, before SightingEndpoints.BuildCommandAsync's file loop
        // ever tries to buffer a fourth file.
        byte[] jpegMagic = [0xFF, 0xD8, 0xFF, 0xE0];
        for (var i = 0; i < 4; i++)
        {
            var photoContent = new ByteArrayContent(jpegMagic);
            photoContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            form.Add(photoContent, "Photos", $"photo{i}.jpg");
        }

        var response = await client.PostAsync("/sightings", form);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("validation_failed");
    }

    [Fact]
    public async Task Uploading_an_unsupported_file_type_for_import_returns_400_not_500()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var form = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent("not a spreadsheet"u8.ToArray());
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(fileContent, "file", "birds.xls");

        var response = await client.PostAsync("/admin/import/preview", form);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        // Now bad_request (was malformed_request) — SpreadsheetReader throws BadRequestException
        // for this case instead of the NotSupportedException the GlobalExceptionHandler used to
        // map generically, so a genuine NotSupportedException elsewhere is a 500 on purpose.
        problem!["code"].ToString().ShouldBe("bad_request");
        problem["detail"].ToString().ShouldBe("Only .csv and .xlsx files are supported.");
    }

    [Fact]
    public async Task A_file_named_xlsx_that_is_not_a_spreadsheet_returns_400_not_500()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var form = new MultipartFormDataContent();
        // The extension is supported, so this reaches new XLWorkbook(stream) inside
        // SpreadsheetReader.ReadExcelCore; the non-ZIP payload fails inside
        // System.IO.Packaging, which throws a type not covered by GlobalExceptionHandler's
        // pre-existing InvalidDataException mapping — without the wrap added in this iteration,
        // this request would 500.
        var fileContent = new ByteArrayContent("not a spreadsheet"u8.ToArray());
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        form.Add(fileContent, "file", "birds.xlsx");

        var response = await client.PostAsync("/admin/import/preview", form);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("bad_request");
        problem["detail"].ToString().ShouldBe(InvalidExcelMessage);
    }

    [Fact]
    public async Task A_truncated_zip_named_xlsx_returns_400_not_500()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        // A ZIP local-file-header signature (PK\x03\x04) followed by a header that declares a
        // compressed/uncompressed size and filename length far larger than the bytes actually
        // present, so a compliant ZIP/OPC reader runs off the end of the stream trying to read a
        // declared-but-absent entry. This pins the corrupt-archive -> 400 contract; this payload lands
        // on the FormatException arm of IsSpreadsheetParseFailure (System.IO.FileFormatException, via
        // System.IO.Packaging), and the IOException arm there remains defensive and untested. The
        // assertion is on the *outcome* (400 with this exact message), not on which specific exception
        // type was caught internally — whichever arm catches it, the contract is a 400.
        var payload = new byte[]
        {
            0x50, 0x4B, 0x03, 0x04, // local file header signature
            0x14, 0x00, // version needed to extract
            0x00, 0x00, // general purpose bit flag
            0x00, 0x00, // compression method (stored)
            0x00, 0x00, 0x00, 0x00, // last mod file time/date
            0x00, 0x00, 0x00, 0x00, // crc-32
            0xFF, 0xFF, 0x00, 0x00, // compressed size (declared far larger than actually present)
            0xFF, 0xFF, 0x00, 0x00, // uncompressed size (declared far larger than actually present)
            0x08, 0x00, // file name length (8)
            0x00, 0x00, // extra field length
        };
        // File name ("xl/wb.xm"), 8 bytes as declared above — but no actual entry data follows,
        // so the declared compressed size (0xFFFF bytes) runs straight off the end of the stream.
        var fileName = "xl/wb.xm"u8.ToArray();
        var truncated = payload.Concat(fileName).ToArray();

        var fileContent = new ByteArrayContent(truncated);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        var form = new MultipartFormDataContent { { fileContent, "file", "birds.xlsx" } };

        var response = await client.PostAsync("/admin/import/preview", form);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("bad_request");
        problem["detail"].ToString().ShouldBe(InvalidExcelMessage);
    }

    [Fact]
    public async Task An_import_file_over_the_test_harness_photo_derived_form_limit_still_reaches_the_spreadsheet_reader()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        // Bigger than the 8000-byte multipart body limit the test harness's photo config would
        // otherwise leave in place (see this file's summary comment), but far under
        // RequestLimits.MaxImportFileBytes (20 MB). Before ImportPreview also carried its own
        // RequestFormLimitsAttribute, MultipartReader truncated this upload and the request
        // failed as 400 malformed_request without ever reaching SpreadsheetReader. With the
        // route's own form limit restated, it now gets far enough to fail for the expected
        // reason instead: the payload isn't a real spreadsheet.
        var payload = new byte[50_000];
        var fileContent = new ByteArrayContent(payload);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        var form = new MultipartFormDataContent { { fileContent, "file", "birds.xlsx" } };

        var response = await client.PostAsync("/admin/import/preview", form);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("bad_request");
        problem["detail"].ToString().ShouldBe(InvalidExcelMessage);
    }

    [Fact]
    public async Task A_photo_over_the_per_file_limit_is_rejected_before_it_is_buffered()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJUPLOAD3", "F:U03", "Orange"));
            return Task.CompletedTask;
        });

        var client = this.CreateClient();
        var form = new MultipartFormDataContent
        {
            { new StringContent("F:U03"), "ColourRingCode" },
            { new StringContent("Orange"), "RingColour" },
            { new StringContent("Alive"), "Status" },
            { new StringContent("HerringGull"), "Species" },
            { new StringContent("2026-01-10"), "Date" },
            { new StringContent("51.38"), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
        };

        // Over the per-file limit (2000 bytes) but well under the resulting multipart body cap
        // (8000 bytes) — proves the pre-buffer size check in SightingEndpoints.BuildCommandAsync
        // fired, not the multipart-body-size limit from the first test above.
        var oversizedPhoto = new byte[3000];
        byte[] jpegMagic = [0xFF, 0xD8, 0xFF, 0xE0];
        Array.Copy(jpegMagic, oversizedPhoto, jpegMagic.Length);
        var photoContent = new ByteArrayContent(oversizedPhoto);
        photoContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        form.Add(photoContent, "Photos", "big.jpg");

        var response = await client.PostAsync("/sightings", form);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("validation_failed");

        // "Photos", not "Photos[0].Length" — the latter is what SubmitSightingCommandValidator's
        // rejection path would produce, which would mean the pre-buffer check never fired.
        var errors = (System.Text.Json.JsonElement)problem["errors"];
        errors.TryGetProperty("Photos", out _).ShouldBeTrue();
    }

    [Theory]
    [InlineData("/admin/import/preview")]
    [InlineData("/admin/import/spotlogs/preview")]
    public async Task A_workbook_with_a_broken_part_reference_returns_400_saying_the_excel_file_is_invalid(string route)
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(BrokenWorkbook.WithMissingPart()), "file", "sightings.xlsx" },
        };

        var response = await client.PostAsync(route, form);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("bad_request");
        problem["detail"].ToString().ShouldBe(InvalidExcelMessage);
    }

    [Theory]
    [InlineData("sheet")]
    [InlineData("hyperlink")]
    public async Task A_workbook_using_an_undefined_relationship_id_returns_400_saying_the_excel_file_is_invalid(string reference)
    {
        var content = reference switch
        {
            "sheet" => BrokenWorkbook.WithUnknownSheetRelationship(),
            "hyperlink" => BrokenWorkbook.WithUnknownHyperlinkRelationship(),
            _ => throw new ArgumentOutOfRangeException(nameof(reference), reference, null),
        };
        var client = await this.CreateAuthenticatedClientAsync();
        var form = new MultipartFormDataContent
        {
            { new ByteArrayContent(content), "file", "sightings.xlsx" },
        };

        var response = await client.PostAsync("/admin/import/preview", form);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("bad_request");
        problem["detail"].ToString().ShouldBe(InvalidExcelMessage);
    }
}
