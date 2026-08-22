namespace Application.Features.Admin.Import;

using System.Text.RegularExpressions;

public static partial class ColourRingParser
{
    // Mirrors SubmitSightingCommandValidator's ColourRingCode rule (minus the optional
    // "<scheme letter>:" prefix, which is stripped from `code` below regardless of which of the
    // two cell shapes it came from): letter+2 digits (J64), 3 digits (654), or digit+2 letters (6JK).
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
        code = open >= 0 && close > open
            ? trimmed[(open + 1)..close].Trim()
            : trimmed[1..].Trim();

        // Skip a leading "<letter>:" prefix if the code already contains one, in either of its
        // two possible positions here: right at the start for the non-parenthesised form (e.g.
        // "W:J64" — the leading letter was already consumed into `colour` above, so `code` here
        // starts with the bare colon), or after an extra scheme letter for the parenthesised
        // form (e.g. "W(F:J64)", where the outer "W" and the inner "F:" are two independent
        // things). Without this, the colon is left dangling on the code, or (for the
        // parenthesised form) the whole scheme prefix is left in `code`, where it would then
        // fail the shape check below outright.
        if (code.Length > 0 && code[0] == ':')
        {
            code = code[1..].Trim();
        }
        else if (code.Length > 1 && char.IsAsciiLetter(code[0]) && code[1] == ':')
        {
            code = code[2..].Trim();
        }

        // Every ring is stored upper-case (see Shared.Formatting.ColourRingCode.Normalize) —
        // this is the only path that creates a bird's ColourRingCode from raw spreadsheet input.
        code = Shared.Formatting.ColourRingCode.Normalize(code)!;

        return CodeShape().IsMatch(code);
    }
}
