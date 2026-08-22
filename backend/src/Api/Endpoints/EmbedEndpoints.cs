namespace Api.Endpoints;

using System.Security.Cryptography;
using System.Text;
using Application.Abstractions;
using Microsoft.Net.Http.Headers;

public static class EmbedEndpoints
{
    public static IEndpointRouteBuilder MapEmbedEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/embeds/{name}", async (string name, HttpContext http, IEmbedStorage storage, CancellationToken ct) =>
            {
                var embed = await storage.OpenAsync(name, ct);
                if (embed is null)
                {
                    return Results.NotFound();
                }

                // This is admin-authored HTML served to anyone with the link, rendered by the
                // frontend inside a sandboxed <iframe> with no allow-same-origin — but a visitor
                // could still navigate to this URL directly, outside that iframe. These headers
                // make the isolation hold either way: the sandboxed CSP strips the document's
                // own origin (no cookies/storage access, no top-level navigation) even when
                // requested directly, and nosniff stops a browser from executing this as
                // anything other than what Content-Type declares.
                http.Response.Headers["Content-Security-Policy"] = "sandbox allow-scripts";
                http.Response.Headers["X-Content-Type-Options"] = "nosniff";

                // Stored file names are timestamp+guid and never reused, so the content behind
                // one is permanently immutable — safe to cache indefinitely and to answer
                // conditional requests from the name alone, with no need to touch the file for a
                // Last-Modified stamp.
                http.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
                var entityTag = new EntityTagHeaderValue(
                    $"\"{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(embed.FileName)))}\"");

                return Results.File(
                    embed.Content,
                    "text/html; charset=utf-8",
                    lastModified: null,
                    entityTag: entityTag,
                    enableRangeProcessing: false);
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.EmbedsPolicy)
            .WithTags("Embeds")
            .WithName("GetEmbed")
            .WithSummary("Download a stored news HTML embed by its file name.")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
