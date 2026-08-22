namespace Api.Endpoints;

using Application.Features.Health;
using MediatR;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", async (ISender sender, CancellationToken ct) =>
            {
                var result = await sender.Send(new HealthQuery(), ct);
                var payload = new
                {
                    status = result.DatabaseUp ? "healthy" : "unhealthy",
                    database = result.DatabaseUp ? "up" : "down",
                };

                return result.DatabaseUp
                    ? Results.Ok(payload)
                    : Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable);
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.HealthPolicy)
            .WithTags("Health")
            .WithName("Health")
            .WithSummary("Liveness and database connectivity check.");

        return app;
    }
}
