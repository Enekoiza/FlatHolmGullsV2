namespace Api.Endpoints;

using System.Globalization;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Api.Common;
using Application.Abstractions;
using Application.Common.Exceptions;
using Application.Features.Admin;
using Application.Features.Admin.Users;
using Application.Features.Admin.Birds;
using Application.Features.Admin.Export;
using Application.Features.Admin.Import;
using Application.Features.Admin.Notifications;
using Application.Features.Admin.NotificationRecipients;
using Application.Features.Admin.Photos;
using Application.Features.Admin.Spotlogs;
using Infrastructure.Identity;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Shared.Errors;

public static class AdminEndpoints
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/admin").WithTags("Admin").RequireAuthorization(AdminSeeder.AdminRole);

        group.MapGet("/overview", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new AdminOverviewQuery(), ct)))
            .WithName("AdminOverview")
            .WithSummary("Dashboard totals and the most recent sightings.")
            .Produces<AdminOverviewResponse>();

        group.MapGet("/observers", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ObserversQuery(), ct)))
            .WithName("AdminObservers")
            .WithSummary("Observers (name + email) with their sighting counts.")
            .Produces<IReadOnlyList<ObserverDto>>();

        group.MapGet("/users", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new UsersQuery(), ct)))
            .WithName("AdminUsers")
            .WithSummary("Public accounts with their status, sighting count and followed birds.")
            .Produces<IReadOnlyList<UserDto>>();

        group.MapPost("/users/{userId}/ban", async (string userId, BanUserRequest? request, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(new BanUserCommand(userId, request?.Reason), ct);
                return Results.NoContent();
            })
            .WithName("BanUser")
            .WithSummary("Stop an account from signing in. Nothing else about it changes.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/users/{userId}/unban", async (string userId, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(new UnbanUserCommand(userId), ct);
                return Results.NoContent();
            })
            .WithName("UnbanUser")
            .WithSummary("Let a banned account sign in again.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/users/{userId}", async (string userId, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(new DeleteUserCommand(userId), ct);
                return Results.NoContent();
            })
            .WithName("DeleteUser")
            .WithSummary("Delete an account and its subscriptions. Its sightings are kept.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/sightings", async (int? page, int? pageSize, string? userId, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new SightingsQuery(page ?? 1, pageSize ?? 200, userId), ct)))
            .WithName("AdminSightings")
            .WithSummary("A page of spotlog sightings, most recent first.")
            .Produces<SightingsPageDto>();

        group.MapGet("/photos", async (int? page, int? pageSize, string? filter, ISender sender, CancellationToken ct) =>
            {
                var parsed = GalleryPhotoFilter.All;
                if (!string.IsNullOrEmpty(filter))
                {
                    // Names only: Enum.TryParse also accepts numbers ("1") and comma lists ("pending,hidden" ORs to Reported).
                    var name = Enum.GetNames<GalleryPhotoFilter>()
                        .FirstOrDefault(n => string.Equals(n, filter, StringComparison.OrdinalIgnoreCase))
                        ?? throw new BadRequestException(ErrorCodes.BadRequest, "The photo filter is not recognised.");
                    parsed = Enum.Parse<GalleryPhotoFilter>(name);
                }

                return Results.Ok(await sender.Send(new GalleryPhotosQuery(page ?? 1, pageSize ?? 100, parsed), ct));
            })
            .WithName("AdminGalleryPhotos")
            .WithSummary("A page of sighting photos, with the gull each belongs to and its dates.")
            .Produces<GalleryPhotosResponse>();

        foreach (var (route, action) in new[]
        {
            ("review", PhotoModerationAction.Approve),
            ("hide", PhotoModerationAction.Hide),
            ("show", PhotoModerationAction.Show),
        })
        {
            group.MapPut($"/photos/{{id:int}}/{route}", async (int id, ISender sender, CancellationToken ct) =>
                {
                    await sender.Send(new ModeratePhotoCommand(id, action), ct);
                    return Results.NoContent();
                })
                .WithName($"AdminPhoto{action}")
                .WithSummary($"Moderate one sighting photo: {route}.")
                .Produces(StatusCodes.Status204NoContent);
        }

        group.MapDelete("/photos/{id:int}", async (int id, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(new DeletePhotoCommand(id), ct);
                return Results.NoContent();
            })
            .WithName("DeleteAdminPhoto")
            .WithSummary("Delete one sighting photo, its file included.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapGet("/photos/{id:int}/file", async (int id, HttpContext http, IPhotoStorage storage, IApplicationDbContext dbContext, CancellationToken ct) =>
            {
                var name = await dbContext.Photos.AsNoTracking()
                    .Where(p => p.Id == id)
                    .Select(p => p.PhotoName)
                    .FirstOrDefaultAsync(ct);
                var photo = name is null ? null : await storage.OpenAsync(name, ct);
                return photo is null
                    ? Results.NotFound()
                    : PhotoEndpoints.OriginalFile(photo, http, PhotoEndpoints.AdminCacheControl);
            })
            // No PhotosPolicy here: that per-IP budget is shared with the public /photos/* routes, and a
            // single gallery page loads 100 thumbnails, so moderating quickly hit 429. These routes are
            // Admin-only and still pass through the global limiter.
            .WithName("AdminPhotoFile")
            .WithSummary("Download a sighting photo, hidden ones included.")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/photos/{id:int}/thumb", async (int id, HttpContext http, IPhotoStorage storage, IApplicationDbContext dbContext, CancellationToken ct) =>
            {
                var name = await dbContext.Photos.AsNoTracking()
                    .Where(p => p.Id == id)
                    .Select(p => p.PhotoName)
                    .FirstOrDefaultAsync(ct);
                var photo = name is null ? null : await storage.OpenThumbnailAsync(name, ct);
                return photo is null
                    ? Results.NotFound()
                    : PhotoEndpoints.ThumbnailFile(photo, http, PhotoEndpoints.AdminCacheControl);
            })
            .WithName("AdminPhotoThumbnail")
            .WithSummary("Download a thumbnail of a sighting photo, hidden ones included.")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/visitors", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new VisitorsQuery(), ct)))
            .WithName("AdminVisitors")
            .WithSummary("Recent page visitors with their IP-derived location and the total count.")
            .Produces<VisitorsResponse>();

        group.MapGet("/subscribers", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new SubscribersQuery(), ct)))
            .WithName("AdminSubscribers")
            .WithSummary("People subscribed to email notifications for each gull.")
            .Produces<IReadOnlyList<SubscriberDto>>();

        group.MapPut("/subscribers/{id:int}/active", async (
                int id,
                SetSubscriberActiveRequest body,
                ISender sender,
                CancellationToken ct) =>
            {
                await sender.Send(new SetSubscriberActiveCommand(id, body.IsActive), ct);
                return Results.NoContent();
            })
            .WithName("SetSubscriberActive")
            .WithSummary("Enable or disable a per-gull email subscription.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapGet("/notification-recipients", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new NotificationRecipientsQuery(), ct)))
            .WithName("AdminNotificationRecipients")
            .WithSummary("Email addresses that get notified when a new sighting is logged.")
            .Produces<IReadOnlyList<NotificationRecipientDto>>();

        group.MapPost("/notification-recipients", async (
                AddNotificationRecipientRequest body,
                ISender sender,
                CancellationToken ct) =>
            {
                var dto = await sender.Send(new AddNotificationRecipientCommand(body.Email), ct);
                return Results.Created($"/admin/notification-recipients/{dto.Id}", dto);
            })
            .WithName("AddNotificationRecipient")
            .WithSummary("Add an email address to be notified when a new sighting is logged.")
            .Produces<NotificationRecipientDto>(StatusCodes.Status201Created);

        group.MapPut("/notification-recipients/{id:int}/active", async (
                int id,
                SetNotificationRecipientActiveRequest body,
                ISender sender,
                CancellationToken ct) =>
            {
                await sender.Send(new SetNotificationRecipientActiveCommand(id, body.IsActive), ct);
                return Results.NoContent();
            })
            .WithName("SetNotificationRecipientActive")
            .WithSummary("Enable or disable an admin notification recipient.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapDelete("/notification-recipients/{id:int}", async (int id, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(new DeleteNotificationRecipientCommand(id), ct);
                return Results.NoContent();
            })
            .WithName("DeleteNotificationRecipient")
            .WithSummary("Remove an admin notification recipient.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapGet("/notifications", async (ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
            {
                var userId = UserId(user);
                return userId is null
                    ? Results.Unauthorized()
                    : Results.Ok(await sender.Send(new NotificationsQuery(userId), ct));
            })
            .WithName("AdminNotifications")
            .WithSummary("Notifications this admin has not read yet.")
            .Produces<NotificationsResponse>();

        group.MapPost("/notifications/read", async (
                MarkNotificationsReadRequest body,
                ClaimsPrincipal user,
                ISender sender,
                CancellationToken ct) =>
            {
                var userId = UserId(user);
                if (userId is null)
                {
                    return Results.Unauthorized();
                }

                await sender.Send(new MarkNotificationsReadCommand(userId, body.Ids ?? []), ct);
                return Results.NoContent();
            })
            .WithName("MarkNotificationsRead")
            .WithSummary("Mark the given notifications as read for this admin; no ids marks all pending ones.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapDelete("/observers/{email}", async (string email, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(new DeleteObserverCommand(email), ct);
                return Results.NoContent();
            })
            .WithName("DeleteObserver")
            .WithSummary("Remove an observer's name/email pairing from the contacts table.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapGet("/birds", async (string search, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new SearchBirdsQuery(search), ct)))
            .WithName("SearchAdminBirds")
            .WithSummary("Search birds by metal ring or colour ring code for manual data correction.")
            .Produces<IReadOnlyList<AdminBirdDto>>();

        group.MapGet("/birds/{metalRing}", async (string metalRing, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new GetBirdQuery(metalRing), ct)))
            .WithName("GetAdminBird")
            .WithSummary("A single bird's editable record, matched exactly by its metal ring.")
            .Produces<AdminBirdDto>();

        group.MapPut("/birds/{metalRing}", async (
                string metalRing,
                UpdateBirdRequest body,
                ISender sender,
                CancellationToken ct) =>
            {
                var command = new UpdateBirdCommand(
                    metalRing,
                    body.Sex,
                    body.Specie,
                    body.Alive,
                    body.Age,
                    body.ColourRingPosition,
                    body.ColourRingCode,
                    body.ColourRingColour,
                    body.Latitude,
                    body.Longitude,
                    body.GridRef,
                    body.PlaceName,
                    body.RingedDateUtc);
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateAdminBird")
            .WithSummary("Correct a bird's biological/observational data, including its colour ring code.")
            .Produces<AdminBirdDto>();

        group.MapPost("/birds/{metalRing}/alive-override/clear", async (string metalRing, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ClearBirdAliveOverrideCommand(metalRing), ct)))
            .WithName("ClearBirdAliveOverride")
            .WithSummary("Hand a bird's Alive value back to automatic derivation from its spotlogs.")
            .Produces<AdminBirdDto>();

        group.MapGet("/birds/{metalRing}/spotlogs", async (string metalRing, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new ListSpotlogsQuery(metalRing), ct)))
            .WithName("ListAdminSpotlogs")
            .WithSummary("List a bird's sightings for manual data correction.")
            .Produces<IReadOnlyList<AdminSpotlogDto>>();

        group.MapPut("/spotlogs/{spotId:int}", async (
                int spotId,
                UpdateSpotlogRequest body,
                ISender sender,
                CancellationToken ct) =>
            {
                var command = new UpdateSpotlogCommand(
                    spotId,
                    body.Ts,
                    body.SubmissionTs,
                    body.Latitude,
                    body.Longitude,
                    body.Email,
                    body.GridRef,
                    body.PlaceName,
                    body.Age,
                    body.Notes,
                    body.IsAlive);
                return Results.Ok(await sender.Send(command, ct));
            })
            .WithName("UpdateAdminSpotlog")
            .WithSummary("Correct a sighting's data.")
            .Produces<AdminSpotlogDto>();

        group.MapDelete("/spotlogs/{spotId:int}", async (int spotId, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(new DeleteSpotlogCommand(spotId), ct);
                return Results.NoContent();
            })
            .WithName("DeleteAdminSpotlog")
            .WithSummary("Delete a sighting and any photos it references.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPost("/import/preview", async (HttpRequest request, ISender sender, CancellationToken ct) =>
            {
                var (fileName, content) = await ReadUploadAsync(request, ct);
                var response = await sender.Send(new ImportPreviewCommand(fileName, content), ct);
                return Results.Ok(response);
            })
            .DisableAntiforgery()
            // These import routes are admin-only (trusted callers), so a generous flat ceiling
            // (RequestLimits.MaxImportFileBytes) is used rather than deriving one from
            // PhotoUploadOptions, which doesn't apply to spreadsheet uploads at all.
            .WithMetadata(new RequestSizeLimitAttribute(RequestLimits.MaxImportFileBytes))
            // RequestSizeLimitAttribute only raises Kestrel's transport ceiling; the multipart parser
            // has its own, taken from the process-wide FormOptions in Program.cs, which is sized from
            // Upload:MaxFileSizeBytes and has nothing to do with spreadsheet imports. Without this the
            // photo config silently caps the "20 MB" import and the failure comes back as a 400
            // malformed_request from MultipartReader instead of a 413. FormFeature merges this
            // endpoint metadata over the DI FormOptions even for a manual ReadFormAsync.
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = RequestLimits.MaxImportFileBytes })
            .WithName("ImportPreview")
            .WithSummary("Parse an uploaded Excel/CSV file and return its columns and detected field mapping.")
            .Produces<ImportPreviewResponse>();

        group.MapPost("/import/commit", async (HttpRequest request, ISender sender, CancellationToken ct) =>
            {
                var (fileName, content) = await ReadUploadAsync(request, ct);
                var form = await request.ReadFormAsync(ct);
                var mappingJson = form["mapping"].ToString();
                var mapping = string.IsNullOrWhiteSpace(mappingJson)
                    ? new Dictionary<string, string>()
                    : JsonSerializer.Deserialize<Dictionary<string, string>>(mappingJson, JsonOptions) ?? [];

                var response = await sender.Send(new ImportBirdsCommand(fileName, content, mapping), ct);
                return Results.Ok(response);
            })
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(RequestLimits.MaxImportFileBytes))
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = RequestLimits.MaxImportFileBytes })
            .WithName("ImportCommit")
            .WithSummary("Import ringed gulls from the uploaded file into BirdBto using the supplied column mapping.")
            .Produces<ImportBirdsResponse>();

        group.MapGet("/import/template", (ISpreadsheetWriter writer, string? format) =>
                BuildTemplateFile(writer, ImportFields.All.Select(f => f.AutoDetect[0]).ToList(), "gulls-import-template", format))
            .WithName("ImportTemplate")
            .WithSummary("Download a blank template showing the columns expected by the gulls import.");

        group.MapPost("/import/spotlogs/preview", async (HttpRequest request, ISender sender, CancellationToken ct) =>
            {
                var (fileName, content) = await ReadUploadAsync(request, ct);
                var response = await sender.Send(new ImportSpotlogsPreviewCommand(fileName, content), ct);
                return Results.Ok(response);
            })
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(RequestLimits.MaxImportFileBytes))
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = RequestLimits.MaxImportFileBytes })
            .WithName("ImportSpotlogsPreview")
            .WithSummary("Parse an uploaded Excel/CSV file of sightings and return its columns and detected field mapping.")
            .Produces<ImportPreviewResponse>();

        group.MapPost("/import/spotlogs/commit", async (HttpRequest request, ISender sender, CancellationToken ct) =>
            {
                var (fileName, content) = await ReadUploadAsync(request, ct);
                var form = await request.ReadFormAsync(ct);
                var mappingJson = form["mapping"].ToString();
                var mapping = string.IsNullOrWhiteSpace(mappingJson)
                    ? new Dictionary<string, string>()
                    : JsonSerializer.Deserialize<Dictionary<string, string>>(mappingJson, JsonOptions) ?? [];

                var response = await sender.Send(new ImportSpotlogsCommand(fileName, content, mapping), ct);
                return Results.Ok(response);
            })
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(RequestLimits.MaxImportFileBytes))
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = RequestLimits.MaxImportFileBytes })
            .WithName("ImportSpotlogsCommit")
            .WithSummary("Import sightings from the uploaded file, resolving each row's colour ring to a gull.")
            .Produces<ImportSpotlogsResponse>();

        group.MapGet("/import/spotlogs/template", (ISpreadsheetWriter writer, string? format) =>
                BuildTemplateFile(writer, SpotlogImportFields.All.Select(f => f.AutoDetect[0]).ToList(), "sightings-import-template", format))
            .WithName("ImportSpotlogsTemplate")
            .WithSummary("Download a blank template showing the columns expected by the sightings import.");

        group.MapGet("/export", async (
                string? since,
                string? format,
                ISender sender,
                ISpreadsheetWriter writer,
                CancellationToken ct) =>
            {
                if (!DateOnly.TryParseExact(since, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var sinceDate))
                {
                    return Results.Problem("Provide a valid 'since' date (yyyy-MM-dd).", statusCode: StatusCodes.Status400BadRequest);
                }

                var exportFormat = ParseExportFormat(format);
                var data = await sender.Send(new ExportBirdsQuery(sinceDate, exportFormat), ct);
                var stamp = sinceDate.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

                if (exportFormat == ExportFormat.Xlsx)
                {
                    var xlsx = writer.WriteXlsx(data.Headers, data.Rows, "Gulls");
                    return Results.File(
                        xlsx,
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        $"gulls-export-{stamp}.xlsx");
                }

                var csv = BuildCsv(data);
                return Results.File(csv, "text/csv", $"gulls-export-{stamp}.csv");
            })
            .WithName("ExportBirds")
            .WithSummary("Export all records of gulls seen since a given date as CSV or Excel.");

        group.MapGet("/export/visitors", async (
                string? format,
                string? since,
                ISender sender,
                ISpreadsheetWriter writer,
                CancellationToken ct) =>
            {
                DateOnly? sinceDate = null;
                if (!string.IsNullOrWhiteSpace(since))
                {
                    if (!DateOnly.TryParseExact(since, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
                    {
                        return Results.Problem("Provide a valid 'since' date (yyyy-MM-dd).", statusCode: StatusCodes.Status400BadRequest);
                    }

                    sinceDate = parsed;
                }

                var exportFormat = ParseExportFormat(format);
                var data = await sender.Send(new ExportVisitorsQuery(exportFormat, sinceDate), ct);
                // A filtered export gets its cutoff stamped into the filename — same reason the
                // birds export does — so it's never mistaken for (or silently overwrites) a full
                // export of the same visitor data downloaded on another day.
                var fileNameStem = sinceDate is { } d
                    ? $"visitors-export-since-{d:yyyyMMdd}"
                    : "visitors-export";

                if (exportFormat == ExportFormat.Xlsx)
                {
                    var xlsx = writer.WriteXlsx(data.Headers, data.Rows, "Visitors");
                    return Results.File(
                        xlsx,
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        $"{fileNameStem}.xlsx");
                }

                var csv = BuildCsv(data);
                return Results.File(csv, "text/csv", $"{fileNameStem}.csv");
            })
            .WithName("ExportVisitors")
            .WithSummary("Export page visitors (IP records) as CSV or Excel, optionally filtered to those since a given date.");

        return app;
    }

    private static IResult BuildTemplateFile(ISpreadsheetWriter writer, IReadOnlyList<string> headers, string fileNameStem, string? format)
    {
        if (string.Equals(format, "csv", StringComparison.OrdinalIgnoreCase))
        {
            var csv = BuildCsv(new ExportData(headers, []));
            return Results.File(csv, "text/csv", $"{fileNameStem}.csv");
        }

        var xlsx = writer.WriteXlsx(headers, [], "Template");
        return Results.File(
            xlsx,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"{fileNameStem}.xlsx");
    }

    private static ExportFormat ParseExportFormat(string? format) =>
        string.Equals(format, "xlsx", StringComparison.OrdinalIgnoreCase)
            || string.Equals(format, "excel", StringComparison.OrdinalIgnoreCase)
            ? ExportFormat.Xlsx
            : ExportFormat.Csv;

    // Writes straight into the MemoryStream via StreamWriter, rather than building the whole
    // CSV as a UTF-16 string (StringBuilder) and then re-encoding it to UTF-8 — on a large
    // export (tens of thousands of rows) that string-then-encode step was a second full-size
    // copy on top of the one already needed. Not disposed here — Results.File owns the stream
    // and disposes it once the response has been sent.
    private static Stream BuildCsv(ExportData data)
    {
        var stream = new MemoryStream();
        using (var writer = new StreamWriter(stream, new UTF8Encoding(true), leaveOpen: true))
        {
            writer.WriteLine(string.Join(",", data.Headers.Select(CsvField)));
            foreach (var row in data.Rows)
            {
                writer.WriteLine(string.Join(",", row.Select(CsvField)));
            }
        }

        stream.Position = 0;
        return stream;
    }

    /// <summary>
    /// The admin's Identity id. JwtBearer maps the token's "sub" claim onto
    /// NameIdentifier by default, so fall back to the raw claim if that mapping is off.
    /// </summary>
    private static string? UserId(ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? user.FindFirstValue(JwtRegisteredClaimNames.Sub);

    private static string CsvField(string value)
    {
        // Neutralise formula-leading characters (=, +, -, @, tab, CR) so a value like
        // "=cmd|'/c calc'!A1" can't be interpreted as a formula when the CSV is opened in
        // Excel/Sheets — this data can originate from an anonymous public sighting submission.
        // Excluded when the whole value is a plain signed number (e.g. a longitude like
        // "-3.13") — '-'/'+' are the only two of these five characters that are also valid
        // leading characters of a real number, and neutralising every one of them corrupted
        // every negative coordinate in the export (most British longitudes) into quoted text
        // that a re-import can't parse back.
        if (value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r'
            && !decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
        {
            value = "'" + value;
        }

        if (value.Contains('"') || value.Contains(',') || value.Contains('\n') || value.Contains('\r'))
        {
            return $"\"{value.Replace("\"", "\"\"")}\"";
        }

        return value;
    }

    private static async Task<(string FileName, byte[] Content)> ReadUploadAsync(HttpRequest request, CancellationToken ct)
    {
        if (!request.HasFormContentType)
        {
            throw new BadRequestException(ErrorCodes.BadRequest, "The request must be multipart/form-data.");
        }

        var form = await request.ReadFormAsync(ct);
        var file = form.Files.GetFile("file")
            ?? form.Files.FirstOrDefault()
            ?? throw new BadRequestException(ErrorCodes.BadRequest, "No file was uploaded.");

        using var memory = new MemoryStream();
        await file.CopyToAsync(memory, ct);
        return (file.FileName, memory.ToArray());
    }
}
