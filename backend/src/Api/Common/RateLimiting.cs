namespace Api.Endpoints;

using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

public static class RateLimiting
{
    public const string SightingsPolicy = "sightings";
    public const string LoginPolicy = "login";
    public const string LookupPolicy = "lookup";
    public const string VisitsPolicy = "visits";
    public const string SubscriptionsPolicy = "subscriptions";
    public const string StatisticsPolicy = "statistics";
    public const string NewsPolicy = "news";
    public const string EmbedsPolicy = "embeds";
    public const string PhotosPolicy = "photos";

    public static IServiceCollection AddRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("RateLimiting");
        var permitLimit = section.GetValue("PermitLimit", 10);
        var windowSeconds = section.GetValue("WindowSeconds", 60);
        var queueLimit = section.GetValue("QueueLimit", 0);

        var loginSection = section.GetSection("Login");
        var loginPermitLimit = loginSection.GetValue("PermitLimit", 10);
        var loginWindowSeconds = loginSection.GetValue("WindowSeconds", 900);
        var loginQueueLimit = loginSection.GetValue("QueueLimit", 0);

        // Given its own, much higher default limit rather than sharing NewsPolicy's bucket: a
        // single visit to /news can render several embedded maps/documents on top of the one
        // GET /news call itself, and sharing one bucket meant a handful of embeds could burn
        // through the same 10/60s budget the listing itself needs.
        var embedsSection = section.GetSection("Embeds");
        var embedsPermitLimit = embedsSection.GetValue("PermitLimit", 200);
        var embedsWindowSeconds = embedsSection.GetValue("WindowSeconds", 60);
        var embedsQueueLimit = embedsSection.GetValue("QueueLimit", 0);

        // Given its own, much higher default limit rather than sharing the generic 10/60s
        // default: a single admin gallery page requests up to 100 thumbnails at once, and the
        // lightbox then fetches a full-resolution original on top of that — well within normal
        // use, but the generic default would 429 it immediately.
        var photosSection = section.GetSection("Photos");
        var photosPermitLimit = photosSection.GetValue("PermitLimit", 400);
        var photosWindowSeconds = photosSection.GetValue("WindowSeconds", 60);
        var photosQueueLimit = photosSection.GetValue("QueueLimit", 0);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.AddPolicy(SightingsPolicy, httpContext =>
            {
                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromSeconds(windowSeconds),
                    QueueLimit = queueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });

            // Guards against unlimited password guessing against /auth/login — the only
            // credential protecting every /admin/* route. Relies on ForwardedHeadersOptions
            // being configured correctly (see Program.cs) so RemoteIpAddress is the real
            // client, not the reverse proxy's.
            options.AddPolicy(LoginPolicy, httpContext =>
            {
                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = loginPermitLimit,
                    Window = TimeSpan.FromSeconds(loginWindowSeconds),
                    QueueLimit = loginQueueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });

            // /birds/lookup is anonymous and can trigger real geocoding calls and DB writes
            // (backfilling place names) per request — without a limit here, a trivial loop can
            // burn paid Google Geocoding quota and hammer the DB from an unauthenticated route.
            options.AddPolicy(LookupPolicy, httpContext =>
            {
                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromSeconds(windowSeconds),
                    QueueLimit = queueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });

            // /visits is anonymous, fires on every page view, and (indirectly, via
            // IIpGeolocator) triggers an outbound call to a third-party service with its own
            // rate limit — an unlimited loop here can both inflate the visitor table without
            // bound and exhaust that third party's quota for every real visitor.
            options.AddPolicy(VisitsPolicy, httpContext =>
            {
                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromSeconds(windowSeconds),
                    QueueLimit = queueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });

            // /subscriptions/{token} is anonymous and keyed by an opaque token rather than a
            // login — without a limit here the token space (a GUID) is still infeasible to
            // brute-force, but this caps the attempt rate regardless.
            options.AddPolicy(SubscriptionsPolicy, httpContext =>
            {
                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromSeconds(windowSeconds),
                    QueueLimit = queueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });

            // /statistics is anonymous and runs a handful of GROUP BY aggregate queries per
            // request — capped like the other anonymous routes so a loop can't hammer MySQL.
            options.AddPolicy(StatisticsPolicy, httpContext =>
            {
                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromSeconds(windowSeconds),
                    QueueLimit = queueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });

            // /news is anonymous — capped like the other anonymous routes.
            options.AddPolicy(NewsPolicy, httpContext =>
            {
                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromSeconds(windowSeconds),
                    QueueLimit = queueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });

            // /embeds/{name} is anonymous — see embedsPermitLimit above for why it gets its own,
            // higher-limit bucket instead of sharing NewsPolicy's.
            options.AddPolicy(EmbedsPolicy, httpContext =>
            {
                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = embedsPermitLimit,
                    Window = TimeSpan.FromSeconds(embedsWindowSeconds),
                    QueueLimit = embedsQueueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });

            // /photos/{name} and /photos/thumb/{name} are anonymous, and the thumbnail route can
            // trigger a full image decode on first request — capped, but much higher than the
            // generic default (see photosPermitLimit above) so normal gallery/lightbox use is
            // never throttled.
            options.AddPolicy(PhotosPolicy, httpContext =>
            {
                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = photosPermitLimit,
                    Window = TimeSpan.FromSeconds(photosWindowSeconds),
                    QueueLimit = photosQueueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });
        });

        return services;
    }
}
