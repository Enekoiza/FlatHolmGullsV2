namespace Shared.Formatting;

/// <summary>
/// Colour ring codes exist in the database in two legitimate forms — with the scheme's "F:"
/// prefix (e.g. "F:J64") and without any prefix (e.g. "J64") — depending on how the bird was
/// entered. Every lookup must accept and match either form regardless of which one is stored.
/// </summary>
public static class ColourRingCode
{
    private const string SchemePrefix = "F:";

    public static (string WithPrefix, string WithoutPrefix) Variants(string code)
    {
        var trimmed = code.Trim();
        return trimmed.StartsWith(SchemePrefix, StringComparison.OrdinalIgnoreCase)
            ? (trimmed, trimmed[SchemePrefix.Length..])
            : (SchemePrefix + trimmed, trimmed);
    }

    /// <summary>
    /// Every colour ring code (and metal ring) is stored upper-case — this is the single place
    /// that invariant is enforced for values on their way into the database, so every write path
    /// (bird import, admin edits) applies exactly the same rule.
    /// </summary>
    [return: System.Diagnostics.CodeAnalysis.NotNullIfNotNull(nameof(code))]
    public static string? Normalize(string? code) => code?.Trim().ToUpperInvariant();

    /// <summary>
    /// The colour ring shown to admins and observers: "{colour} {code}" when the bird has both,
    /// falling back to <paramref name="fallback"/> (usually the metal ring) when it doesn't.
    /// </summary>
    [return: System.Diagnostics.CodeAnalysis.NotNullIfNotNull(nameof(fallback))]
    public static string? DisplayRing(string? colourRingColour, string? colourRingCode, string? fallback)
    {
        var ring = string.Join(" ", new[] { colourRingColour, colourRingCode }.Where(part => !string.IsNullOrWhiteSpace(part)));
        return string.IsNullOrWhiteSpace(ring) ? fallback : ring;
    }

    /// <summary>
    /// Masks a metal ring by hiding its 3 middle digits with '*', mirroring the frontend's own
    /// maskMetalRing (frontend/src/utils.ts) — kept in sync with it by algorithm, not by sharing
    /// code across the two runtimes. For any public-facing content that only has a metal ring to
    /// fall back on (no colour ring recorded) and must never show it in full — e.g. a subscriber
    /// notification email, as opposed to admin-only content, which can show it unmasked.
    /// </summary>
    public static string MaskMetalRing(string ring)
    {
        var digitIndexes = new List<int>();
        for (var i = 0; i < ring.Length; i++)
        {
            if (ring[i] is >= '0' and <= '9')
            {
                digitIndexes.Add(i);
            }
        }

        var start = (digitIndexes.Count - 3) / 2;
        var middle = digitIndexes.Count <= 3 ? digitIndexes : digitIndexes.GetRange(Math.Max(start, 0), 3);
        var hide = new HashSet<int>(middle);

        var chars = ring.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (hide.Contains(i))
            {
                chars[i] = '*';
            }
        }

        return new string(chars);
    }
}
