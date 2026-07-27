namespace Infrastructure.Geocoding;

using System.Globalization;
using System.Text.Json;
using Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

public sealed class GoogleReverseGeocoder : IReverseGeocoder
{
    // birdbto.PlaceName is varchar(255); clamp defensively so an unusually long
    // formatted address can never fail the save (spotlog.PlaceName is a text column).
    private const int MaxPlaceNameLength = 255;

    private static readonly string[] LocalityTypes =
    [
        "postal_town",
        "locality",
        "sublocality",
        "administrative_area_level_3",
        "administrative_area_level_2",
        "administrative_area_level_1",
    ];

    private readonly HttpClient httpClient;
    private readonly ILogger<GoogleReverseGeocoder> logger;
    private readonly string? apiKey;

    public GoogleReverseGeocoder(
        HttpClient httpClient,
        IOptions<GoogleGeocodingOptions> options,
        ILogger<GoogleReverseGeocoder> logger)
    {
        this.httpClient = httpClient;
        this.logger = logger;
        this.apiKey = options.Value.ApiKey;
    }

    public async Task<string?> GetPlaceNameAsync(decimal latitude, decimal longitude, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(this.apiKey))
        {
            this.logger.LogWarning("Google geocoding API key is not configured (GoogleGeoLocApiKey).");
            return null;
        }

        try
        {
            var lat = latitude.ToString(CultureInfo.InvariantCulture);
            var lon = longitude.ToString(CultureInfo.InvariantCulture);
            var requestUri = $"maps/api/geocode/json?latlng={lat},{lon}&key={Uri.EscapeDataString(this.apiKey)}";

            using var response = await this.httpClient.GetAsync(requestUri, cancellationToken);
            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            var placeName = this.ReadPlaceName(document.RootElement);

            return placeName is { Length: > MaxPlaceNameLength }
                ? placeName[..MaxPlaceNameLength]
                : placeName;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            this.logger.LogWarning(exception, "Reverse geocoding failed for {Lat},{Lon}", latitude, longitude);
            return null;
        }
    }

    private string? ReadPlaceName(JsonElement root)
    {
        var status = root.TryGetProperty("status", out var statusElement) ? statusElement.GetString() : null;
        if (!string.Equals(status, "OK", StringComparison.Ordinal))
        {
            this.logger.LogWarning("Google geocoding returned status {Status}.", status);
            return null;
        }

        if (!root.TryGetProperty("results", out var results)
            || results.ValueKind != JsonValueKind.Array
            || results.GetArrayLength() == 0)
        {
            return null;
        }

        // Prefer the most precise human-readable address, skipping grid "Plus Code" results.
        foreach (var result in results.EnumerateArray())
        {
            if (IsPlusCode(result))
            {
                continue;
            }

            var formatted = GetString(result, "formatted_address");
            if (!string.IsNullOrWhiteSpace(formatted))
            {
                return formatted;
            }
        }

        // Fallback: build a readable "Locality, Country" from the first result's components.
        return BuildLocality(results[0]);
    }

    private static bool IsPlusCode(JsonElement result)
    {
        if (!result.TryGetProperty("types", out var types) || types.ValueKind != JsonValueKind.Array)
        {
            return false;
        }

        foreach (var type in types.EnumerateArray())
        {
            if (type.ValueKind == JsonValueKind.String && type.GetString() == "plus_code")
            {
                return true;
            }
        }

        return false;
    }

    private static string? BuildLocality(JsonElement result)
    {
        if (!result.TryGetProperty("address_components", out var components)
            || components.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        string? locality = null;
        foreach (var localityType in LocalityTypes)
        {
            locality = FindComponent(components, localityType);
            if (locality is not null)
            {
                break;
            }
        }

        var country = FindComponent(components, "country");

        if (locality is not null && country is not null)
        {
            return $"{locality}, {country}";
        }

        return locality ?? country;
    }

    private static string? FindComponent(JsonElement components, string type)
    {
        foreach (var component in components.EnumerateArray())
        {
            if (!component.TryGetProperty("types", out var types) || types.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var candidate in types.EnumerateArray())
            {
                if (candidate.ValueKind == JsonValueKind.String && candidate.GetString() == type)
                {
                    return GetString(component, "long_name");
                }
            }
        }

        return null;
    }

    private static string? GetString(JsonElement element, string property)
        => element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
