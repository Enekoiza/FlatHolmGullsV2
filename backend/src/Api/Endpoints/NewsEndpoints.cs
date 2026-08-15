namespace Api.Endpoints;

using Application.Common.Exceptions;
using Application.Features.News;
using Infrastructure.Identity;
using MediatR;
using Shared.Errors;

public static class NewsEndpoints
{
    public static IEndpointRouteBuilder MapNewsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/news", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new NewsQuery(), ct)))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.NewsPolicy)
            .WithTags("News")
            .WithName("GetNews")
            .WithSummary("Every published news item, newest first.")
            .Produces<IReadOnlyList<NewsItemDto>>();

        var group = app.MapGroup("/admin/news").WithTags("Admin").RequireAuthorization(AdminSeeder.AdminRole);

        group.MapPost("/", async (CreateNewsRequest body, ISender sender, CancellationToken ct) =>
            {
                var dto = await sender.Send(new CreateNewsCommand(body.Title, body.Body), ct);
                return Results.Created($"/news/{dto.Id}", dto);
            })
            .WithName("CreateNews")
            .WithSummary("Publish a new news item.")
            .Produces<NewsItemDto>(StatusCodes.Status201Created);

        group.MapPut("/{id:int}", async (int id, UpdateNewsRequest body, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new UpdateNewsCommand(id, body.Title, body.Body), ct)))
            .WithName("UpdateNews")
            .WithSummary("Edit a news item's title/body (its published date never changes).")
            .Produces<NewsItemDto>();

        group.MapDelete("/{id:int}", async (int id, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(new DeleteNewsCommand(id), ct);
                return Results.NoContent();
            })
            .WithName("DeleteNews")
            .WithSummary("Remove a news item.")
            .Produces(StatusCodes.Status204NoContent);

        group.MapPost("/photos", async (HttpRequest request, ISender sender, CancellationToken ct) =>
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

                var result = await sender.Send(
                    new UploadNewsPhotoCommand(file.FileName, file.ContentType, memory.ToArray()), ct);
                return Results.Ok(result);
            })
            .DisableAntiforgery()
            .WithName("UploadNewsPhoto")
            .WithSummary("Upload a photo to embed in a news item's body; returns its served URL.")
            .Produces<UploadNewsPhotoResult>();

        return app;
    }
}
