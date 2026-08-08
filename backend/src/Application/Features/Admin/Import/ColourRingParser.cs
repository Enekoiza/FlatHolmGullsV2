namespace Application.Features.Admin.Import;

public static class ColourRingParser
{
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

        return !string.IsNullOrWhiteSpace(code);
    }
}
