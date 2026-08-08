namespace Api.Endpoints;

using Application.Features.Statistics;
using MediatR;
using Microsoft.AspNetCore.RateLimiting;

public static class StatisticsEndpoints
{
    public static IEndpointRouteBuilder MapStatisticsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/statistics", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new StatisticsQuery(), ct)))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.StatisticsPolicy)
            .WithTags("Statistics")
            .WithName("GetStatistics")
            .WithSummary("Aggregate public statistics: sightings by year, visitor countries, and the oldest living gulls.")
            .Produces<StatisticsResponse>();

        return app;
    }
}
