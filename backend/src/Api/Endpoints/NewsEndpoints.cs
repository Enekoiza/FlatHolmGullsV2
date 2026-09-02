namespace Api.Endpoints;

using Api.Common;
using Application.Abstractions;
using Application.Common.Exceptions;
using Application.Features.News;
using Infrastructure.Identity;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.DependencyInjection;
using Shared.Errors;

public static class NewsEndpoints
{
    public const string NewsOutputCacheTag = "news";

    public static IEndpointRouteBuilder MapNewsEndpoints(this IEndpointRouteBuilder app)
    {
        // Resolved once at endpoint-mapping time (this runs at startup, after AddInfrastructure
        // has registered it as a plain singleton instance) so /photos can opt back up above the
        // global JSON-sized Kestrel limit set in Program.cs.
        var uploadOptionsForLimit = app.ServiceProvider.GetRequiredService<PhotoUploadOptions>();
        // POST /admin/news/photos reads a single file (form.Files.GetFile("file") ??
        // form.Files.FirstOrDefault()) and rejects anything over MaxFileSizeBytes before
        // buffering, so MaxFileCount — which only matters for the multi-photo /sightings route —
        // must not inflate this route's ceiling.
        var maxPhotoBodySize = RequestLimits.MultipartBodyBytes(1, uploadOptionsForLimit.MaxFileSizeBytes);
        var maxEmbedBodySize = RequestLimits.MultipartBodyBytes(1, UploadNewsEmbedCommandValidator.MaxSizeBytes);

        app.MapGet("/news", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new NewsQuery(), ct)))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.NewsPolicy)
            // Anonymous, identical for every caller, and reads up to 200 full article bodies from
            // MySQL on every single page view — the data behind it only changes when an admin
            // publishes/edits/deletes a post, which evicts this tag immediately (see the
            // create/update/delete lambdas below — eviction lives here rather than in the
            // MediatR handlers to keep ASP.NET Core caching concerns out of the Application
            // layer). A GET already in flight when a write lands can still read pre-write data
            // and cache it after the eviction runs, pinning stale content for up to the full
            // window below — accepted here the same way it already is for /statistics.
            // SetVaryByHeader("Origin") mirrors StatisticsEndpoints — see its comment for why
            // (UseCors runs before UseOutputCache).
            .CacheOutput(policy => policy.Expire(TimeSpan.FromMinutes(10)).Tag(NewsOutputCacheTag).SetVaryByHeader("Origin"))
            .WithTags("News")
            .WithName("GetNews")
            .WithSummary("Every published news item, newest first.")
            .Produces<IReadOnlyList<NewsItemDto>>();

        var group = app.MapGroup("/admin/news").WithTags("Admin").RequireAuthorization(AdminSeeder.AdminRole);

        group.MapPost("/", async (CreateNewsRequest body, ISender sender, IOutputCacheStore outputCache, CancellationToken ct) =>
            {
                var dto = await sender.Send(new CreateNewsCommand(body.Title, body.Body), ct);
                // CancellationToken.None: the write already committed, so a client disconnect at
                // this exact moment must not skip invalidation and leave /news stale.
                await outputCache.EvictByTagAsync(NewsOutputCacheTag, CancellationToken.None);
                // No "/news/{id}" route exists to point a Location header at — GET /news only
                // ever returns the whole list.
                return Results.Created((string?)null, dto);
            })
            .WithName("CreateNews")
            .WithSummary("Publish a new news item.")
            .Produces<NewsItemDto>(StatusCodes.Status201Created);

        group.MapPut("/{id:int}", async (int id, UpdateNewsRequest body, ISender sender, IOutputCacheStore outputCache, CancellationToken ct) =>
            {
                var dto = await sender.Send(new UpdateNewsCommand(id, body.Title, body.Body), ct);
                await outputCache.EvictByTagAsync(NewsOutputCacheTag, CancellationToken.None);
                return Results.Ok(dto);
            })
            .WithName("UpdateNews")
            .WithSummary("Edit a news item's title/body (its published date never changes).")
            .Produces<NewsItemDto>();

        group.MapDelete("/{id:int}", async (int id, ISender sender, IOutputCacheStore outputCache, CancellationToken ct) =>
            {
                await sender.Send(new DeleteNewsCommand(id), ct);
                await outputCache.EvictByTagAsync(NewsOutputCacheTag, CancellationToken.None);
                return Results.NoContent();
            })
            .WithName("DeleteNews")
            .WithSummary("Remove a news item.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPost("/photos", async (HttpRequest request, ISender sender, PhotoUploadOptions uploadOptions, CancellationToken ct) =>
            {
                if (!request.HasFormContentType)
                {
                    throw new BadRequestException(ErrorCodes.BadRequest, "The request must be multipart/form-data.");
                }

                var form = await request.ReadFormAsync(ct);
                var file = form.Files.GetFile("file")
                    ?? form.Files.FirstOrDefault()
                    ?? throw new BadRequestException(ErrorCodes.BadRequest, "No file was uploaded.");

                // Checked before buffering (matches /embeds below) so an oversized upload is
                // rejected without first copying the whole thing into memory.
                if (file.Length > uploadOptions.MaxFileSizeBytes)
                {
                    throw new BadRequestException(
                        ErrorCodes.BadRequest,
                        $"The photo must be {uploadOptions.MaxFileSizeBytes / (1024 * 1024)} MB or smaller.");
                }

                using var memory = new MemoryStream((int)file.Length);
                await file.CopyToAsync(memory, ct);

                var result = await sender.Send(
                    new UploadNewsPhotoCommand(file.FileName, file.ContentType, memory.ToArray()), ct);
                return Results.Ok(result);
            })
            .DisableAntiforgery()
            // Raises this route back above the global JSON-sized Kestrel limit set in Program.cs.
            .WithMetadata(new RequestSizeLimitAttribute(maxPhotoBodySize))
            .WithName("UploadNewsPhoto")
            .WithSummary("Upload a photo to embed in a news item's body; returns its served URL.")
            .Produces<UploadNewsPhotoResult>();

        group.MapPost("/embeds", async (HttpRequest request, ISender sender, CancellationToken ct) =>
            {
                if (!request.HasFormContentType)
                {
                    throw new BadRequestException(ErrorCodes.BadRequest, "The request must be multipart/form-data.");
                }

                var form = await request.ReadFormAsync(ct);
                var file = form.Files.GetFile("file")
                    ?? form.Files.FirstOrDefault()
                    ?? throw new BadRequestException(ErrorCodes.BadRequest, "No file was uploaded.");

                // Checked before buffering (unlike /photos) so an oversized upload is rejected
                // without first copying the whole thing into memory.
                if (file.Length > UploadNewsEmbedCommandValidator.MaxSizeBytes)
                {
                    throw new BadRequestException(
                        ErrorCodes.BadRequest,
                        $"The file must be {UploadNewsEmbedCommandValidator.MaxSizeBytes / (1024 * 1024)} MB or smaller.");
                }

                using var memory = new MemoryStream((int)file.Length);
                await file.CopyToAsync(memory, ct);

                var result = await sender.Send(new UploadNewsEmbedCommand(memory.ToArray()), ct);
                return Results.Ok(result);
            })
            .DisableAntiforgery()
            // Raises this route back above the global JSON-sized Kestrel limit set in Program.cs.
            .WithMetadata(new RequestSizeLimitAttribute(maxEmbedBodySize))
            // This route's ceiling comes from UploadNewsEmbedCommandValidator.MaxSizeBytes, not
            // Upload:MaxFileSizeBytes, so the global multipart form limit can be smaller than what
            // this route advertises — restate it here for the multipart parser too.
            .WithMetadata(new RequestFormLimitsAttribute { MultipartBodyLengthLimit = maxEmbedBodySize })
            .WithName("UploadNewsEmbed")
            .WithSummary("Upload a standalone HTML document to embed in a news item's body; returns its served URL.")
            .Produces<UploadNewsEmbedResult>();

        return app;
    }
}
