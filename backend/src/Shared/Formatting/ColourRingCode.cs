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
    /// The colour ring shown to the public: "{colour} {code}" when the bird has a colour ring
    /// code, falling back to <paramref name="publicId"/> otherwise — never the metal ring, not
    /// even masked (a masked metal ring still reveals most of it — see PublicId's own doc comment
    /// on <see cref="Domain.Entities.BirdBto"/> for why that's not good enough). Unlike
    /// <see cref="DisplayRing"/>, a colour alone (no code) also falls back: it isn't a usable,
    /// distinguishing identifier on its own, and every bird has a PublicId to use instead.
    /// </summary>
    public static string PublicDisplayRing(string? colourRingColour, string? colourRingCode, string publicId) =>
        string.IsNullOrWhiteSpace(colourRingCode)
            ? publicId
            : DisplayRing(colourRingColour, colourRingCode, publicId);
}
