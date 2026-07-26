namespace Api.Endpoints;

using Api.Common;
using Application.Features.Visitors;
using MediatR;
using Microsoft.AspNetCore.RateLimiting;

public static class VisitorEndpoints
{
    public static IEndpointRouteBuilder MapVisitorEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/visits", async (HttpContext http, ISender sender, CancellationToken ct) =>
            {
                var (ip, isMobile) = VisitorContext.From(http);
                await sender.Send(new RecordVisitCommand(ip, isMobile), ct);
                return Results.NoContent();
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.VisitsPolicy)
            .WithTags("Visitors")
            .WithName("RecordVisit")
            .WithSummary("Record a page visit with the visitor's IP-derived location.")
            .Produces(StatusCodes.Status204NoContent);

        return app;
    }
}
