namespace Api.Endpoints;

using System.Globalization;
using Api.Common;
using Application.Abstractions;
using Application.Features.Sightings.Submit;
using Application.Features.Visitors;
using Domain.Enums;
using FluentValidation;
using FluentValidation.Results;
using MediatR;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

public static class SightingEndpoints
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

                var response = await sender.Send(command!, ct);

                var (ip, isMobile) = VisitorContext.From(request.HttpContext);
                try
                {
                    await sender.Send(
                        new MarkVisitorSubmissionCommand(
                            ip,
                            isMobile,
                            HasPhoto: command!.Photos.Count > 0,
                            HasEmail: !string.IsNullOrWhiteSpace(command.Email)),
                        ct);
                }
                catch
                {
                    // Visitor tracking is best-effort; never fail the submission because of it.
                }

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
            .ProducesProblem(StatusCodes.Status422UnprocessableEntity);

        return app;
    }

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

        var observerName = NullIfBlank(form["ObserverName"].ToString());
        var email = NullIfBlank(form["Email"].ToString());
        var notes = NullIfBlank(form["Notes"].ToString());
        var notifyOnFutureSightings = bool.TryParse(form["NotifyOnFutureSightings"].ToString(), out var notify) && notify;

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

            using var memory = new MemoryStream();
            // Synchronous CopyTo blocks the thread-pool thread for the duration of the drain;
            // with up to MaxFileCount * MaxFileSizeBytes per request, that's real time spent
            // blocked under concurrent submissions instead of yielding the thread.
            await file.CopyToAsync(memory, cancellationToken);
            photos.Add(new UploadedPhoto(file.FileName, file.ContentType, memory.ToArray()));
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
                observerName,
                email,
                notes,
                notifyOnFutureSightings,
                photos,
                submissionId),
            failures);
    }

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
}
