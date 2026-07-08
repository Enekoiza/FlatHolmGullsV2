namespace Infrastructure.Geocoding;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Application.Abstractions;
using Microsoft.Extensions.Logging;

public sealed class IpApiGeolocator : IIpGeolocator
{
    private readonly HttpClient httpClient;
    private readonly ILogger<IpApiGeolocator> logger;

    public IpApiGeolocator(HttpClient httpClient, ILogger<IpApiGeolocator> logger)
    {
        this.httpClient = httpClient;
        this.logger = logger;
    }

    public async Task<IpGeolocation?> LocateAsync(string? ip, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(ip) || IsLocalOrPrivate(ip))
        {
            return null;
        }

        try
        {
            var response = await this.httpClient.GetFromJsonAsync<IpApiResponse>(
                $"json/{ip}?fields=status,country,city", cancellationToken);

            if (response is null || !string.Equals(response.Status, "success", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return new IpGeolocation(response.Country, response.City);
        }
        catch (Exception exception)
        {
            this.logger.LogWarning(exception, "IP geolocation failed for {Ip}.", ip);
            return null;
        }
    }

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
                || (bytes[0] == 192 && bytes[1] == 168);
        }

        return false;
    }

    private sealed record IpApiResponse(
        [property: JsonPropertyName("status")] string? Status,
        [property: JsonPropertyName("country")] string? Country,
        [property: JsonPropertyName("city")] string? City);
}
