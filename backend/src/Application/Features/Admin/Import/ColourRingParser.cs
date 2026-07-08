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
            code = trimmed[1..].Trim();
        }

        return !string.IsNullOrWhiteSpace(code);
    }
}
