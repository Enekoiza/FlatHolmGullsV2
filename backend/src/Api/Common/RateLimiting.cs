namespace Api.Endpoints;

using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

public static class RateLimiting
{
    public const string SightingsPolicy = "sightings";
    public const string LoginPolicy = "login";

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
        });

        return services;
    }
}
