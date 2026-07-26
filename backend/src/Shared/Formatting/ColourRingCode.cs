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
}
