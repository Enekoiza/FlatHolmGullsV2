namespace Api.Endpoints;

using Application.Features.Reference;
using Application.Features.RingColours;
using Infrastructure.Identity;
using MediatR;

public static class ReferenceEndpoints
{
    public static IEndpointRouteBuilder MapReferenceEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/reference", () => Results.Ok(ReferenceData.Create()))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.ReferencePolicy)
            .WithTags("Reference")
            .WithName("GetReferenceData")
            .WithSummary("Allowed Status and Species values (RingColour is free text for now).")
            .Produces<ReferenceDataResponse>();

        app.MapGet("/ring-colours", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new RingColoursQuery(), ct)))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.ReferencePolicy)
            .WithTags("Reference")
            .WithName("GetRingColours")
            .WithSummary("Ring colours offered in the sighting form, with their enabled state.")
            .Produces<IReadOnlyList<RingColourDto>>();

        app.MapPut("/admin/ring-colours/{name}", async (
                string name,
                UpdateRingColourRequest body,
                ISender sender,
                CancellationToken ct) =>
            {
                await sender.Send(new UpdateRingColourCommand(name, body.Enabled), ct);
                return Results.NoContent();
            })
            .RequireAuthorization(AdminSeeder.AdminRole)
            .WithTags("Admin")
            .WithName("UpdateRingColour")
            .WithSummary("Enable or disable a ring colour in the sighting form.")
            .Produces(StatusCodes.Status204NoContent);

        return app;
    }
}
