namespace Api.Endpoints;

using System.Security.Cryptography;
using System.Text;
using Application.Abstractions;
using Application.Features.Photos;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

public static class PhotoEndpoints
{
    // Public photos are immutable by name, so they are cached for a year. Known, accepted
    // limitation: hiding a photo does not purge copies already held by browsers, proxies or a
    // CDN; they may keep serving it until they expire.
    internal const string PublicCacheControl = "public, max-age=31536000, immutable";
    internal const string AdminCacheControl = "private, max-age=3600";

    public static IEndpointRouteBuilder MapPhotoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/photos/{name}", async (string name, HttpContext http, IPhotoStorage storage, IApplicationDbContext dbContext, CancellationToken ct) =>
            {
                if (await IsHiddenAsync(dbContext, name, ct))
                {
                    return Results.NotFound();
                }

                var photo = await storage.OpenAsync(name, ct);
                if (photo is null)
                {
                    return Results.NotFound();
                }

                return OriginalFile(photo, http, PublicCacheControl);
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.PhotosPolicy)
            .WithTags("Photos")
            .WithName("GetPhoto")
            .WithSummary("Download a stored sighting photo by its file name.")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        app.MapGet("/photos/thumb/{name}", async (string name, HttpContext http, IPhotoStorage storage, IApplicationDbContext dbContext, CancellationToken ct) =>
            {
                if (await IsHiddenAsync(dbContext, name, ct))
                {
                    return Results.NotFound();
                }

                var photo = await storage.OpenThumbnailAsync(name, ct);
                if (photo is null)
                {
                    return Results.NotFound();
                }

                return ThumbnailFile(photo, http, PublicCacheControl);
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.PhotosPolicy)
            .WithTags("Photos")
            .WithName("GetPhotoThumbnail")
            .WithSummary("Download a resized thumbnail of a stored sighting photo, generated on first request.")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        app.MapPost("/photos/{id:int}/report", async (int id, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(new ReportPhotoCommand(id), ct);
                return Results.NoContent();
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.ReportsPolicy)
            .WithTags("Photos")
            .WithName("ReportPhoto")
            .WithSummary("Report a sighting photo as inappropriate so an administrator can review it.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }

    internal static IResult OriginalFile(StoredPhoto photo, HttpContext http, string cacheControl)
    {
        // Stored file names are timestamp+guid and never reused, so the content behind
        // one is permanently immutable — safe to answer conditional/range requests from the
        // name alone, with no need to touch the file for a Last-Modified stamp.
        http.Response.Headers.CacheControl = cacheControl;
        var entityTag = new EntityTagHeaderValue(
            $"\"{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(photo.FileName)))}\"");

        return Results.File(
            photo.Content,
            photo.ContentType,
            photo.FileName,
            lastModified: null,
            entityTag: entityTag,
            enableRangeProcessing: true);
    }

    internal static IResult ThumbnailFile(StoredPhoto photo, HttpContext http, string cacheControl)
    {
        http.Response.Headers.CacheControl = cacheControl;

        // photo.ContentType distinguishes the two possible bodies behind this route: a
        // real thumbnail is always "image/jpeg" (see FileSystemPhotoStorage), while a
        // photo that couldn't be decoded falls back to serving the original as-is, under
        // whatever content type that original actually is. Folding ContentType into the
        // ETag means those two cases can never collide on the same tag — without it, a
        // JPEG original and its own (differently-encoded) thumbnail would be
        // indistinguishable to a cache keyed only on the file name.
        var entityTag = new EntityTagHeaderValue(
            $"\"{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"thumb:{photo.ContentType}:{photo.FileName}")))}\"");

        return Results.File(
            photo.Content,
            photo.ContentType,
            photo.FileName,
            lastModified: null,
            entityTag: entityTag,
            enableRangeProcessing: true);
    }

    // A hidden photo must disappear even though its file is still on disk. A name with no row
    // (legacy files, news photos) is served as before.
    private static Task<bool> IsHiddenAsync(IApplicationDbContext dbContext, string name, CancellationToken ct) =>
        dbContext.Photos.AsNoTracking().AnyAsync(p => p.PhotoName == name && p.IsHidden, ct);
}
