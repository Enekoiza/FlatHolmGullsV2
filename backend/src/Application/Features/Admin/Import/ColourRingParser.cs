namespace Application.Features.Admin.Import;

using System.Text.RegularExpressions;

public static partial class ColourRingParser
{
    // Mirrors SubmitSightingCommandValidator's ColourRingCode rule (minus the optional
    // "<scheme letter>:" prefix, which this parser strips into `colour` separately, never
    // leaving it in `code`): letter+2 digits (J64), 3 digits (654), or digit+2 letters (6JK).
    // Without this, a malformed cell (a stray note, a mis-split value) would import as-is and
    // silently never match a future public sighting/lookup for that ring — the exact class of
    // "quietly orphaned data" bug this validation exists to catch at import time instead.
    [GeneratedRegex("^([A-Za-z0-9][0-9]{2}|[0-9][A-Za-z]{2})$")]
    private static partial Regex CodeShape();

    private static readonly Dictionary<char, string> ColourByLetter = new()
    {
        ['W'] = "White",
        ['Y'] = "Yellow",
        ['O'] = "Orange",
        ['R'] = "Red",
        ['G'] = "Green",
        ['B'] = "Blue",
        ['K'] = "Black",
    };

    public static bool TryParse(string? value, out string colour, out string code)
    {
        colour = string.Empty;
        code = string.Empty;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        var letter = char.ToUpperInvariant(trimmed[0]);
        colour = ColourByLetter.GetValueOrDefault(letter, letter.ToString());

        var open = trimmed.IndexOf('(');
        var close = trimmed.IndexOf(')');
        if (open >= 0 && close > open)
        {
            code = trimmed[(open + 1)..close].Trim();
        }
        else
        {
            // Skip a leading "<letter>:" prefix if the cell already contains one (e.g. "W:J64")
            // instead of the bare "WJ64" form — otherwise the colon is left dangling on the code.
            var rest = trimmed[1..];
            code = (rest.Length > 0 && rest[0] == ':' ? rest[1..] : rest).Trim();
        }

        // Every ring is stored upper-case (see Shared.Formatting.ColourRingCode.Normalize) —
        // this is the only path that creates a bird's ColourRingCode from raw spreadsheet input.
        code = Shared.Formatting.ColourRingCode.Normalize(code)!;

        return CodeShape().IsMatch(code);
    }
}
