namespace Api.Endpoints;

using System.Threading.RateLimiting;
using Api.Common;
using Microsoft.AspNetCore.RateLimiting;

public static class RateLimiting
{
    public const string SightingsPolicy = "sightings";
    public const string LoginPolicy = "login";
    public const string AccountPolicy = "account";
    public const string LookupPolicy = "lookup";
    public const string VisitsPolicy = "visits";
    public const string SubscriptionsPolicy = "subscriptions";
    public const string StatisticsPolicy = "statistics";
    public const string NewsPolicy = "news";
    public const string EmbedsPolicy = "embeds";
    public const string PhotosPolicy = "photos";
    public const string HealthPolicy = "health";
    public const string ReportsPolicy = "reports";
    public const string ReferencePolicy = "reference";

    public static IServiceCollection AddRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("RateLimiting");
        var permitLimit = section.GetValue("PermitLimit", 10);
        var windowSeconds = section.GetValue("WindowSeconds", 60);
        var queueLimit = section.GetValue("QueueLimit", 0);

        var accountSection = section.GetSection("Account");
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
        // default: this policy protects the public /photos/* routes (bird page, galleries,
        // lightbox), where one page can request many images at once — well within normal use,
        // but the generic default would 429 it immediately. The admin photo routes no longer
        // use it, so moderating from the admin gallery doesn't spend this budget.
        var photosSection = section.GetSection("Photos");
        var photosPermitLimit = photosSection.GetValue("PermitLimit", 400);
        var photosWindowSeconds = photosSection.GetValue("WindowSeconds", 60);
        var photosQueueLimit = photosSection.GetValue("QueueLimit", 0);

        // /health, /reference and /ring-colours previously had no policy at all — since
        // RequireRateLimiting is opt-in per route, an endpoint that forgets to opt in is
        // completely unthrottled. /health is the dangerous one: every request opens a pooled
        // MySQL connection, so an unthrottled loop can exhaust the connection pool and the VPS
        // CPU, degrading every other route, and blocks even longer during a real DB outage
        // because of EnableRetryOnFailure. A generous per-IP limit is enough to stop a loop while
        // never affecting a normal uptime monitor polling every 10-30s.
        // Photo reports are anonymous and each one can send an email, so the limit is small.
        var reportsSection = section.GetSection("Reports");
        var reportsPermitLimit = reportsSection.GetValue("PermitLimit", 5);
        var reportsWindowSeconds = reportsSection.GetValue("WindowSeconds", 60);
        var reportsQueueLimit = reportsSection.GetValue("QueueLimit", 0);

        var healthSection = section.GetSection("Health");
        var healthPermitLimit = healthSection.GetValue("PermitLimit", 30);
        var healthWindowSeconds = healthSection.GetValue("WindowSeconds", 60);
        var healthQueueLimit = healthSection.GetValue("QueueLimit", 0);

        var referenceSection = section.GetSection("Reference");
        var referencePermitLimit = referenceSection.GetValue("PermitLimit", permitLimit);
        var referenceWindowSeconds = referenceSection.GetValue("WindowSeconds", windowSeconds);
        var referenceQueueLimit = referenceSection.GetValue("QueueLimit", queueLimit);

        // Deliberately generous and configurable independently of every named policy above — see
        // GlobalLimiter's own comment below for why it exists at all. A literal here (rather than
        // reading from configuration like every other limit) would mean tests could never raise
        // it, and the full suite's combined request volume across 200+ tests sharing one
        // (unforwarded) IP partition would trip it well before any individual test's own policy.
        var globalSection = section.GetSection("Global");
        var globalPermitLimit = globalSection.GetValue("PermitLimit", 1000);
        var globalWindowSeconds = globalSection.GetValue("WindowSeconds", 60);

        services.AddSingleton<SightingBatchLimiter>();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // A backstop, not a replacement for the policies below: GlobalLimiter applies to
            // every request in addition to whichever named policy (if any) an endpoint opted
            // into, so a future route that ships without RequireRateLimiting still isn't
            // completely unthrottled by omission the way /health, /reference and /ring-colours
            // were. Deliberately generous — it should never be the limiter that actually trips
            // for a route that configured its own tighter policy.
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
            {
                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = globalPermitLimit,
                    Window = TimeSpan.FromSeconds(globalWindowSeconds),
                    QueueLimit = 0,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });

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

            // Registration and password links send email, and account changes check a password.
            options.AddPolicy(AccountPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = accountSection.GetValue("PermitLimit", 10),
                        Window = TimeSpan.FromSeconds(accountSection.GetValue("WindowSeconds", 900)),
                        QueueLimit = 0,
                    }));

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

            options.AddPolicy(ReportsPolicy, httpContext =>
            {
                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = reportsPermitLimit,
                    Window = TimeSpan.FromSeconds(reportsWindowSeconds),
                    QueueLimit = reportsQueueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });

            options.AddPolicy(HealthPolicy, httpContext =>
            {
                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = healthPermitLimit,
                    Window = TimeSpan.FromSeconds(healthWindowSeconds),
                    QueueLimit = healthQueueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });

            // Shared by /reference and /ring-colours — both anonymous, both fetched once per
            // page load, capped like the other anonymous routes so a loop can't hammer them.
            options.AddPolicy(ReferencePolicy, httpContext =>
            {
                var partitionKey = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
                return RateLimitPartition.GetFixedWindowLimiter(partitionKey, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = referencePermitLimit,
                    Window = TimeSpan.FromSeconds(referenceWindowSeconds),
                    QueueLimit = referenceQueueLimit,
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                });
            });
        });

        return services;
    }
}
