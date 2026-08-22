namespace Application.Features.Health;

using Application.Abstractions;
using MediatR;
using Microsoft.Extensions.Caching.Memory;

public sealed class HealthQueryHandler : IRequestHandler<HealthQuery, HealthResponse>
{
    // /health is anonymous and, until a rate-limiting policy was added alongside this handler,
    // had no limit at all — every call opened a pooled MySQL connection. Caching the result for
    // a few seconds means even a burst of legitimate traffic (multiple uptime monitors, a load
    // balancer's own health probes) only actually touches the database once per window, on top
    // of whatever the rate limit itself now bounds.
    private const string CacheKey = "health:database-up";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(5);

    private readonly IApplicationDbContext dbContext;
    private readonly IMemoryCache cache;

    public HealthQueryHandler(IApplicationDbContext dbContext, IMemoryCache cache)
    {
        this.dbContext = dbContext;
        this.cache = cache;
    }

    public async Task<HealthResponse> Handle(HealthQuery request, CancellationToken cancellationToken)
    {
        if (this.cache.TryGetValue(CacheKey, out bool cachedDatabaseUp))
        {
            return new HealthResponse(cachedDatabaseUp);
        }

        var databaseUp = await this.CanConnectAsync(cancellationToken);
        this.cache.Set(CacheKey, databaseUp, CacheDuration);

        return new HealthResponse(databaseUp);
    }

    private async Task<bool> CanConnectAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await this.dbContext.Database.CanConnectAsync(cancellationToken);
        }
        catch
        {
            return false;
        }
    }
}
