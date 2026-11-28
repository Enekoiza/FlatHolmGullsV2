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
    // Species, ObserverName and NotifyOnFutureSightings are deliberately left out.
    //
    // Stored as `<version>:<hex>`. Any change to the fields, their order or their normalisation
    // needs a new version and a new branch in Contradicts, so rows stored with an older version are
    // still compared using that version. A value whose version this build does not know is not
    // compared, like a row without a fingerprint.
    private const string CurrentVersion = "v1";

    public static string Compute(SubmitSightingCommand request) => ComputeV1(request);

    public static bool Contradicts(string? stored, SubmitSightingCommand request)
    {
        if (stored is null)
        {
            return false;
        }

        var separator = stored.IndexOf(':', StringComparison.Ordinal);
        var version = separator < 0 ? null : stored[..separator];

        return version switch
        {
            "v1" => !string.Equals(stored, ComputeV1(request), StringComparison.Ordinal),
            _ => false,
        };
    }

    private static string ComputeV1(SubmitSightingCommand request)
    {
        string?[] parts =
        [
            "v1",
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

        return $"v1:{Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)))}";
    }

    // Rounded the way MySQL rounds into decimal(9,6), with a single representation of zero.
    private static string Coordinate(decimal value)
    {
        var rounded = Math.Round(value, 6, MidpointRounding.AwayFromZero);
        return (rounded == 0m ? 0m : rounded).ToString("F6", CultureInfo.InvariantCulture);
    }
}
