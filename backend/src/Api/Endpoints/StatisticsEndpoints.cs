namespace Api.Endpoints;

using Application.Features.Statistics;
using MediatR;
using Microsoft.AspNetCore.RateLimiting;

public static class StatisticsEndpoints
{
    public const string StatisticsOutputCacheTag = "statistics";

    public static IEndpointRouteBuilder MapStatisticsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/statistics", async (ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new StatisticsQuery(), ct)))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.StatisticsPolicy)
            // The underlying data (sightings, visitor countries, oldest gulls) changes at most a
            // few times a day — every visit to the Statistics page otherwise re-runs several
            // full-table aggregate queries for identical output. Tagged so integration tests can
            // evict it between runs (see IntegrationTestBase) — this endpoint's response would
            // otherwise leak across tests that seed different data within the same cache window.
            //
            // VaryByHeader("Origin") matters because UseCors runs before UseOutputCache
            // (Program.cs), so a cache MISS stores the response with that request's
            // Access-Control-Allow-Origin header already baked in. Cors:AllowedOrigins lists
            // more than one origin in production (apex + www) — without varying by Origin, a
            // cache HIT for origin B would replay origin A's ACAO header and break CORS for B
            // until the entry expires.
            .CacheOutput(policy => policy.Expire(TimeSpan.FromMinutes(10)).Tag(StatisticsOutputCacheTag).SetVaryByHeader("Origin"))
            .WithTags("Statistics")
            .WithName("GetStatistics")
            .WithSummary("Aggregate public statistics: sightings by year, visitor countries, and the oldest living gulls.")
            .Produces<StatisticsResponse>();

        return app;
    }
}
