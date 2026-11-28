namespace Application.Features.Sightings.Submit;

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Shared.Formatting;

/// <summary>
/// Digest of the details a client sent with an Idempotency-Key, so a retry can be told apart from
/// a key reused for something else.
/// </summary>
public static class SubmissionFingerprint
{
    // Species, ObserverName and NotifyOnFutureSightings are deliberately left out. Any change to
    // the fields, their order or their normalisation must bump this version, and rows stored with
    // an older version must still be compared using that older version.
    private const string Version = "v1";

    public static string Compute(SubmitSightingCommand request)
    {
        string?[] parts =
        [
            Version,
            ColourRingCode.Variants(request.ColourRingCode.ToUpperInvariant()).WithoutPrefix,
            request.RingColour.Trim().ToUpperInvariant(),
            request.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Coordinate(request.Latitude),
            Coordinate(request.Longitude),
            request.Status.ToString(),
            request.Email?.ToUpperInvariant(),
            request.Notes,
            request.Photos.Count.ToString(CultureInfo.InvariantCulture),
        ];

        // JSON keeps null distinct from an empty string and escapes anything that could otherwise
        // be read as a boundary between two values.
        var json = JsonSerializer.Serialize(parts);

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    // Rounded the way MySQL rounds into decimal(9,6), with a single representation of zero.
    private static string Coordinate(decimal value)
    {
        var rounded = Math.Round(value, 6, MidpointRounding.AwayFromZero);
        return (rounded == 0m ? 0m : rounded).ToString("F6", CultureInfo.InvariantCulture);
    }
}
