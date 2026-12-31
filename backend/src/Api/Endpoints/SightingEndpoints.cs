namespace Api.Endpoints;

using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Api.Common;
using Application.Abstractions;
using Application.Features.Sightings.Submit;
using Application.Features.Sightings.SubmitBatch;
using Application.Features.Visitors;
using Domain.Enums;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Application.Abstractions;
using Application.Features.Account;
using System.Security.Claims;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Shared.Errors;

public static partial class SightingEndpoints
{
    private static readonly string[] DateFormats = ["yyyy-MM-dd", "dd/MM/yyyy"];

    public static IEndpointRouteBuilder MapSightingEndpoints(this IEndpointRouteBuilder app)
    {
        // Resolved once at endpoint-mapping time (this runs at startup, after AddInfrastructure
        // has registered it as a plain singleton instance) so /sightings can opt back up above
        // the global JSON-sized Kestrel limit set in Program.cs.
        var uploadOptionsForLimit = app.ServiceProvider.GetRequiredService<PhotoUploadOptions>();
        var maxMultipartBodySize = RequestLimits.MultipartBodyBytes(uploadOptionsForLimit.MaxFileCount, uploadOptionsForLimit.MaxFileSizeBytes);

        app.MapPost("/sightings", async (HttpRequest request, ISender sender, PhotoUploadOptions uploadOptions, CancellationToken ct) =>
            {
                if (HasUnusableToken(request))
                {
                    return SessionExpired();
                }

                if (!request.HasFormContentType)
                {
                    throw new ValidationException(
                        [new ValidationFailure("Form", "The request must be multipart/form-data.")]);
                }

                var submissionId = ReadIdempotencyKey(request, out var keyFailure);
                if (keyFailure is not null)
                {
                    throw new ValidationException([keyFailure]);
                }

                var form = await request.ReadFormAsync(ct);
                var (command, failures) = await BuildCommandAsync(form, uploadOptions.MaxFileCount, uploadOptions.MaxFileSizeBytes, submissionId, ct);

                if (failures.Count > 0)
                {
                    throw new ValidationException(failures);
                }

                if (await SignedInObserverAsync(request.HttpContext, sender, ct) is { } observer)
                {
                    command = command! with { ObserverName = observer.FullName, Email = observer.Email, UserId = observer.UserId };
                }

                var response = await sender.Send(command!, ct);

                await MarkVisitorAsync(
                    request.HttpContext,
                    sender,
                    hasPhoto: command!.Photos.Count > 0,
                    hasEmail: !string.IsNullOrWhiteSpace(command.Email),
                    ct);

                return Results.Created($"/sightings/{response.SpotId}", response);
            })
            .AllowAnonymous()
            .DisableAntiforgery()
            // Raises this route back above the global JSON-sized Kestrel limit set in Program.cs.
            .WithMetadata(new RequestSizeLimitAttribute(maxMultipartBodySize))
            .RequireRateLimiting(RateLimiting.SightingsPolicy)
            .WithTags("Sightings")
            .WithName("SubmitSighting")
            .WithSummary("Submit a public sighting with one or more photos (multipart/form-data).")
            .Accepts<IFormFile>("multipart/form-data")
            .Produces<SubmitSightingResponse>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        var maxBatchBodySize = RequestLimits.BatchBodyBytes(uploadOptionsForLimit.MaxBatchSizeBytes);

        app.MapPost("/sightings/batch", async Task<Results<Ok<SubmitSightingBatchResponse>, ProblemHttpResult>> (
                HttpRequest request,
                ISender sender,
                PhotoUploadOptions uploadOptions,
                SightingBatchLimiter limiter,
                CancellationToken ct) =>
            {
                if (HasUnusableToken(request))
                {
                    return SessionExpired();
                }

                if (!request.HasFormContentType)
                {
                    throw new ValidationException(
                        [new ValidationFailure("Form", "The request must be multipart/form-data.")]);
                }

                var form = await request.ReadFormAsync(ct);
                var batch = ReadBatchForm(form, uploadOptions);

                // Checked before any photo is buffered, so a client over its limit costs no memory.
                // A batch rejected above, or of an invalid size, takes no permits.
                var address = request.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                if (batch.Entries.Count is > 0 and <= SubmitSightingBatchCommand.MaxBirds
                    && !limiter.TryAcquire(address, batch.Entries.Count))
                {
                    return TooManySightings(limiter.PermitLimit);
                }

                var command = await BuildBatchCommandAsync(form, batch, uploadOptions, ct);
                if (await SignedInObserverAsync(request.HttpContext, sender, ct) is { } observer)
                {
                    command = command with { ObserverName = observer.FullName, Email = observer.Email, UserId = observer.UserId };
                }

                var response = await sender.Send(command, ct);

                await MarkVisitorAsync(
                    request.HttpContext,
                    sender,
                    hasPhoto: command.Birds.Any(b => b.Photos.Count > 0),
                    hasEmail: !string.IsNullOrWhiteSpace(command.Email),
                    ct);

                return TypedResults.Ok(response);
            })
            .AllowAnonymous()
            .DisableAntiforgery()
            .WithMetadata(new RequestSizeLimitAttribute(maxBatchBodySize))
            // The process-wide FormOptions limit is sized for a single sighting.
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = maxBatchBodySize })
            .RequireRateLimiting(RateLimiting.SightingsPolicy)
            .WithTags("Sightings")
            .WithName("SubmitSightingBatch")
            .WithSummary("Submit several gulls seen on the same date and place (multipart/form-data).")
            .Accepts<IFormFile>("multipart/form-data")
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        return app;
    }

    // These routes are anonymous, so a rejected token would otherwise be ignored and a signed-in
    // user's sighting saved without their account, with nothing to tell them.
    private static bool HasUnusableToken(HttpRequest request) =>
        request.Headers.Authorization.Count > 0 && request.HttpContext.User.Identity?.IsAuthenticated != true;

    private static ProblemHttpResult SessionExpired() =>
        TypedResults.Problem(
            detail: "Your session has expired. Please sign in again and resend your sighting.",
            statusCode: StatusCodes.Status401Unauthorized,
            title: "Session expired.",
            extensions: new Dictionary<string, object?> { ["code"] = ErrorCodes.SessionExpired });

    // The administrator records sightings on other people's behalf, so theirs keep the form's details.
    private static async Task<AccountIdentity?> SignedInObserverAsync(
        HttpContext httpContext, ISender sender, CancellationToken cancellationToken)
    {
        var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
        return userId is null || httpContext.User.IsInRole(AuthenticatedUser.AdminRoleName)
            ? null
            : await sender.Send(new AccountIdentityQuery(userId), cancellationToken);
    }

    private static ProblemHttpResult TooManySightings(int permitLimit) =>
        TypedResults.Problem(
            detail: $"You can submit up to {permitLimit} gulls per minute. Please wait a minute and try again.",
            statusCode: StatusCodes.Status429TooManyRequests,
            title: "Too many sightings.",
            extensions: new Dictionary<string, object?> { ["code"] = ErrorCodes.RateLimited });

    private static async Task MarkVisitorAsync(
        HttpContext httpContext, ISender sender, bool hasPhoto, bool hasEmail, CancellationToken cancellationToken)
    {
        var (ip, isMobile) = VisitorContext.From(httpContext);
        try
        {
            await sender.Send(new MarkVisitorSubmissionCommand(ip, isMobile, hasPhoto, hasEmail), cancellationToken);
        }
        catch
        {
            // Visitor tracking is best-effort; never fail the submission because of it.
        }
    }

    // Shared details that cannot be read reject the whole batch; a problem with one gull is
    // attached to that gull, so the others can still be saved.
    private static BatchForm ReadBatchForm(IFormCollection form, PhotoUploadOptions uploadOptions)
    {
        var failures = new List<ValidationFailure>();

        var date = ParseDate(form["Date"].ToString(), failures);
        var latitude = ParseDecimal(form["Latitude"].ToString(), "Latitude", failures);
        var longitude = ParseDecimal(form["Longitude"].ToString(), "Longitude", failures);
        var entries = ParseBirds(form["Birds"].ToString(), failures);
        if (entries.Count > SubmitSightingBatchCommand.MaxBirds)
        {
            failures.Add(new ValidationFailure("Birds", $"You can submit at most {SubmitSightingBatchCommand.MaxBirds} gulls at a time."));
        }

        var photosByBird = GroupPhotosByBird(form.Files, entries.Count, failures);

        // Checked before any photo is buffered.
        if (form.Files.Sum(file => file.Length) > uploadOptions.MaxBatchSizeBytes)
        {
            failures.Add(new ValidationFailure(
                "Photos",
                $"The photos in one batch must total {uploadOptions.MaxBatchSizeBytes / (1024 * 1024)} MB or less."));
        }

        if (failures.Count > 0)
        {
            throw new ValidationException(failures);
        }

        return new BatchForm(date, latitude, longitude, entries, photosByBird);
    }

    private static async Task<SubmitSightingBatchCommand> BuildBatchCommandAsync(
        IFormCollection form, BatchForm batch, PhotoUploadOptions uploadOptions, CancellationToken cancellationToken)
    {
        var birds = new List<BatchBird>(batch.Entries.Count);
        for (var index = 0; index < batch.Entries.Count; index++)
        {
            birds.Add(await BuildBirdAsync(batch.Entries[index], batch.PhotosByBird[index], uploadOptions, cancellationToken));
        }

        var observer = ReadObserver(form);
        return new SubmitSightingBatchCommand(
            batch.Date,
            batch.Latitude,
            batch.Longitude,
            observer.Name,
            observer.Email,
            observer.NotifyOnFutureSightings,
            birds);
    }

    private static List<BatchBirdForm> ParseBirds(string json, List<ValidationFailure> failures)
    {
        try
        {
            var birds = JsonSerializer.Deserialize<List<BatchBirdForm?>>(json, JsonSerializerOptions.Web);
            if (birds is not null && birds.All(b => b is not null))
            {
                return birds!;
            }
        }
        catch (JsonException)
        {
        }

        failures.Add(new ValidationFailure("Birds", "The list of gulls could not be read."));
        return [];
    }

    // Each photo is posted as "Photos[n]", where n is the position of its gull in "Birds".
    private static ILookup<int, IFormFile> GroupPhotosByBird(
        IFormFileCollection files, int birdCount, List<ValidationFailure> failures)
    {
        var photos = files.Select(file => (Match: PhotoFieldName().Match(file.Name), File: file)).ToList();
        var hasStray = photos.Any(p =>
            !p.Match.Success
            || !int.TryParse(p.Match.Groups[1].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var index)
            || index >= birdCount);

        if (hasStray)
        {
            failures.Add(new ValidationFailure("Photos", "Every photo must belong to one of the gulls."));
            return Enumerable.Empty<IFormFile>().ToLookup(_ => 0);
        }

        return photos.ToLookup(
            p => int.Parse(p.Match.Groups[1].ValueSpan, CultureInfo.InvariantCulture),
            p => p.File);
    }

    private static async Task<BatchBird> BuildBirdAsync(
        BatchBirdForm entry,
        IEnumerable<IFormFile> files,
        PhotoUploadOptions uploadOptions,
        CancellationToken cancellationToken)
    {
        var failures = new List<ValidationFailure>();
        var status = ParseEnum<SightingStatus>(entry.Status ?? string.Empty, "Status", "status", failures);
        var species = ParseEnum<GullSpecies>(entry.Species ?? string.Empty, "Species", "species", failures);

        // Neither an excess of photos nor an oversized one is buffered: the gull is already
        // going to be reported as failed.
        var attached = files.ToList();
        var photos = new List<UploadedPhoto>();
        if (attached.Count > uploadOptions.MaxFileCount)
        {
            failures.Add(new ValidationFailure("Photos", $"You can attach at most {uploadOptions.MaxFileCount} photos."));
        }
        else if (attached.Any(file => file.Length > uploadOptions.MaxFileSizeBytes))
        {
            failures.Add(new ValidationFailure(
                "Photos", $"Each photo must be {uploadOptions.MaxFileSizeBytes / (1024 * 1024)} MB or smaller."));
        }
        else
        {
            foreach (var file in attached)
            {
                photos.Add(await ReadPhotoAsync(file, cancellationToken));
            }
        }

        return new BatchBird(
            entry.SubmissionId == Guid.Empty ? null : entry.SubmissionId,
            entry.ColourRingCode ?? string.Empty,
            entry.RingColour ?? string.Empty,
            status,
            species,
            NullIfBlank(entry.Notes ?? string.Empty),
            photos,
            failures);
    }

    private static async Task<UploadedPhoto> ReadPhotoAsync(IFormFile file, CancellationToken cancellationToken)
    {
        using var memory = new MemoryStream();
        // Synchronous CopyTo would block the thread-pool thread for the duration of the drain,
        // which adds up under concurrent submissions.
        await file.CopyToAsync(memory, cancellationToken);
        return new UploadedPhoto(file.FileName, file.ContentType, memory.ToArray());
    }

    [GeneratedRegex(@"^Photos\[(\d{1,3})\]$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PhotoFieldName();

    // Optional. A client that retries a request it never saw the response to sends the same key
    // again so the API returns the sighting it already recorded instead of creating a second one.
    private static Guid? ReadIdempotencyKey(HttpRequest request, out ValidationFailure? failure)
    {
        failure = null;

        if (!request.Headers.TryGetValue("Idempotency-Key", out var values) || string.IsNullOrWhiteSpace(values.ToString()))
        {
            return null;
        }

        if (Guid.TryParse(values.ToString(), out var key) && key != Guid.Empty)
        {
            return key;
        }

        failure = new ValidationFailure("Idempotency-Key", "The Idempotency-Key header must be a valid GUID.");
        return null;
    }

    private static async Task<(SubmitSightingCommand? Command, List<ValidationFailure> Failures)> BuildCommandAsync(
        IFormCollection form, int maxFileCount, long maxFileSizeBytes, Guid? submissionId, CancellationToken cancellationToken)
    {
        var failures = new List<ValidationFailure>();

        // Checked before the buffering loop below, not just by SubmitSightingCommandValidator
        // afterwards — an anonymous caller could otherwise stay under the total request-body
        // size limit (Program.cs) while sending far more files than the count limit allows,
        // forcing the server to fully copy and array-allocate every one of them before the
        // validator ever got a chance to reject the request for having too many.
        if (form.Files.Count > maxFileCount)
        {
            failures.Add(new ValidationFailure("Photos", $"You can attach at most {maxFileCount} photos."));
            return (null, failures);
        }

        var colourRingCode = form["ColourRingCode"].ToString();
        var ringColour = form["RingColour"].ToString();

        var observer = ReadObserver(form);
        var notes = NullIfBlank(form["Notes"].ToString());

        var status = ParseEnum<SightingStatus>(form["Status"].ToString(), "Status", "status", failures);
        var species = ParseEnum<GullSpecies>(form["Species"].ToString(), "Species", "species", failures);
        var date = ParseDate(form["Date"].ToString(), failures);
        var latitude = ParseDecimal(form["Latitude"].ToString(), "Latitude", failures);
        var longitude = ParseDecimal(form["Longitude"].ToString(), "Longitude", failures);

        var photos = new List<UploadedPhoto>();
        foreach (var file in form.Files)
        {
            if (file.Length > maxFileSizeBytes)
            {
                // Rejected before the copy, not just by SubmitSightingCommandValidator afterwards —
                // otherwise an anonymous caller stays under the multipart body limit while forcing the
                // server to buffer and array-allocate every oversized file first. Returns immediately
                // (like the count check above) rather than continuing: the request is already doomed,
                // so there is nothing to gain from buffering the files after this one.
                failures.Add(new ValidationFailure("Photos", $"Each photo must be {maxFileSizeBytes / (1024 * 1024)} MB or smaller."));
                return (null, failures);
            }

            photos.Add(await ReadPhotoAsync(file, cancellationToken));
        }

        if (failures.Count > 0)
        {
            return (null, failures);
        }

        return (
            new SubmitSightingCommand(
                colourRingCode,
                ringColour,
                status,
                species,
                date,
                latitude,
                longitude,
                observer.Name,
                observer.Email,
                notes,
                observer.NotifyOnFutureSightings,
                photos,
                submissionId),
            failures);
    }

    private static (string? Name, string? Email, bool NotifyOnFutureSightings) ReadObserver(IFormCollection form) =>
        (
            NullIfBlank(form["ObserverName"].ToString()),
            NullIfBlank(form["Email"].ToString()),
            bool.TryParse(form["NotifyOnFutureSightings"].ToString(), out var notify) && notify);

    private static string? NullIfBlank(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static TEnum ParseEnum<TEnum>(string value, string property, string label, List<ValidationFailure> failures)
        where TEnum : struct, Enum
    {
        if (Enum.TryParse<TEnum>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed))
        {
            return parsed;
        }

        failures.Add(new ValidationFailure(property, $"Please select a valid {label}."));
        return default;
    }

    private static DateOnly ParseDate(string value, List<ValidationFailure> failures)
    {
        if (DateOnly.TryParseExact(value, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            return date;
        }

        failures.Add(new ValidationFailure("Date", "Please provide a valid date (dd/MM/yyyy)."));
        return default;
    }

    private static decimal ParseDecimal(string value, string property, List<ValidationFailure> failures)
    {
        if (decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
        {
            return number;
        }

        failures.Add(new ValidationFailure(property, $"{property} must be a valid number."));
        return default;
    }

    private sealed record BatchForm(
        DateOnly Date,
        decimal Latitude,
        decimal Longitude,
        IReadOnlyList<BatchBirdForm> Entries,
        ILookup<int, IFormFile> PhotosByBird);
}
