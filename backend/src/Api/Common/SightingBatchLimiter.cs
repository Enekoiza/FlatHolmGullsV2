namespace Api.Common;

using System.Threading.RateLimiting;

/// <summary>
/// Caps how many sightings one IP address can send in batches. The rate-limiting middleware
/// counts requests and runs before the body is read, so this is applied by the endpoint once it
/// knows how many gulls the batch holds.
/// </summary>
public sealed class SightingBatchLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<string> limiter;

    public SightingBatchLimiter(IConfiguration configuration)
    {
        var section = configuration.GetSection("RateLimiting:SightingBatches");
        var permitLimit = section.GetValue("PermitLimit", 100);
        var window = TimeSpan.FromSeconds(section.GetValue("WindowSeconds", 60));

        this.PermitLimit = permitLimit;
        this.limiter = PartitionedRateLimiter.Create<string, string>(address =>
            RateLimitPartition.GetFixedWindowLimiter(address, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = window,
                QueueLimit = 0,
            }));
    }

    public int PermitLimit { get; }

    /// <summary>Takes one permit per sighting, or none at all when they do not all fit.</summary>
    public bool TryAcquire(string address, int sightings)
    {
        // A request for more permits than the window ever holds throws rather than failing.
        if (sightings > this.PermitLimit)
        {
            return false;
        }

        using var lease = this.limiter.AttemptAcquire(address, sightings);
        return lease.IsAcquired;
    }

    public void Dispose() => this.limiter.Dispose();
}
