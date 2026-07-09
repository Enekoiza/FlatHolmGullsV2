namespace Api.Endpoints;

using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

public static class HealthEndpoints
{
    public static IEndpointRouteBuilder MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", async (FlatHolmGullsDbContext dbContext, CancellationToken ct) =>
            {
                var databaseUp = await CanConnectAsync(dbContext, ct);
                var payload = new
                {
                    status = databaseUp ? "healthy" : "unhealthy",
                    database = databaseUp ? "up" : "down",
                };

                return databaseUp
                    ? Results.Ok(payload)
                    : Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable);
            })
            .AllowAnonymous()
            .WithTags("Health")
            .WithName("Health")
            .WithSummary("Liveness and database connectivity check.");

        return app;
    }

    private static async Task<bool> CanConnectAsync(FlatHolmGullsDbContext dbContext, CancellationToken ct)
    {
        try
        {
            return await dbContext.Database.CanConnectAsync(ct);
        }
        catch
        {
            return false;
        }
    }
}
