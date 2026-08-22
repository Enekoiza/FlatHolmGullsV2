namespace Infrastructure.Geocoding;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Application.Abstractions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

public sealed class IpApiGeolocator : IIpGeolocator
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(24);

    private readonly HttpClient httpClient;
    private readonly IMemoryCache cache;
    private readonly ILogger<IpApiGeolocator> logger;

    public IpApiGeolocator(HttpClient httpClient, IMemoryCache cache, ILogger<IpApiGeolocator> logger)
    {
        this.httpClient = httpClient;
        this.cache = cache;
        this.logger = logger;
    }

    public async Task<IpGeolocation?> LocateAsync(string? ip, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ip) || IsLocalOrPrivate(ip))
        {
            return null;
        }

        // ip-api.com's free tier caps at ~45 requests/minute; a repeat visitor (or a handful of
        // requests in a burst) would otherwise cost a fresh outbound call every time and can
        // trip that limit, after which every real visitor's geolocation starts failing too.
        var cacheKey = $"ip-geo:{ip}";
        if (this.cache.TryGetValue(cacheKey, out IpGeolocation? cached))
        {
            return cached;
        }

        var (result, cacheable) = await this.FetchAsync(ip, cancellationToken);
        if (cacheable)
        {
            this.cache.Set(cacheKey, result, CacheDuration);
        }

        return result;
    }

    // Distinguishes a genuine ip-api answer (success or a real "fail" status) — safe to cache
    // for a day — from a transport failure (timeout, DNS, non-2xx) or the caller cancelling its
    // own request, neither of which tells us anything about this IP. Caching those as "no
    // location" would silently blind every visit from that IP for 24 hours even though the
    // service recovers seconds later.
    private async Task<(IpGeolocation? Result, bool Cacheable)> FetchAsync(string ip, CancellationToken cancellationToken)
    {
        try
        {
            var response = await this.httpClient.GetFromJsonAsync<IpApiResponse>(
                $"json/{ip}?fields=status,country,city", cancellationToken);

            if (response is null || !string.Equals(response.Status, "success", StringComparison.OrdinalIgnoreCase))
            {
                return (null, true);
            }

            // Visitor.Country/City are varchar(255) — ip-api.com's own documented values are far
            // shorter than that, but nothing about this being a third-party response guarantees
            // it, and an unclamped value that happened to exceed the column width would turn a
            // routine visit-recording write into a 500 for that visitor.
            return (new IpGeolocation(Clamp(response.Country), Clamp(response.City)), true);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            this.logger.LogWarning(exception, "IP geolocation failed for {Ip}.", ip);
            return (null, false);
        }
    }

    private static string? Clamp(string? value) =>
        value is not null && value.Length > 255 ? value[..255] : value;

    private static bool IsLocalOrPrivate(string ip)
    {
        if (!IPAddress.TryParse(ip, out var address))
        {
            return true;
        }

        if (IPAddress.IsLoopback(address))
        {
            return true;
        }

        var bytes = address.GetAddressBytes();
        if (bytes.Length == 4)
        {
            return bytes[0] == 10
                || (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31)
                || (bytes[0] == 192 && bytes[1] == 168)
                // 100.64.0.0/10 — carrier-grade NAT (CGNAT), common behind mobile networks.
                || (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127)
                // 169.254.0.0/16 — link-local.
                || (bytes[0] == 169 && bytes[1] == 254);
        }

        if (bytes.Length == 16)
        {
            // fc00::/7 — unique local addresses; fe80::/10 — link-local.
            return (bytes[0] & 0xFE) == 0xFC || (bytes[0] == 0xFE && (bytes[1] & 0xC0) == 0x80);
        }

        return false;
    }

    private sealed record IpApiResponse(
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("country")] string? Country,
        [property: JsonPropertyName("city")] string? City);
}
