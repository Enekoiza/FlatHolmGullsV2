namespace Api.Endpoints;

using Application.Abstractions;

public static class PhotoEndpoints
{
    public static IEndpointRouteBuilder MapPhotoEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/photos/{name}", async (string name, IPhotoStorage storage, CancellationToken ct) =>
            {
                var photo = await storage.OpenAsync(name, ct);
                return photo is null
                    ? Results.NotFound()
                    : Results.File(photo.Content, photo.ContentType, photo.FileName);
            })
            .AllowAnonymous()
            .WithTags("Photos")
            .WithName("GetPhoto")
            .WithSummary("Download a stored sighting photo by its file name.")
            .Produces(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
