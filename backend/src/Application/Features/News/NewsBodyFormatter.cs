namespace Application.Features.News;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// Lets an admin separate paragraphs in the News editor with a blank line instead of typing
/// &lt;p&gt;/&lt;br&gt; by hand. Idempotent: a block that already starts with a block-level tag
/// (typically because it was already formatted on a previous save, or because "Add photo"/
/// "Add map / HTML" inserted an &lt;img&gt;/&lt;iframe&gt;) is left untouched, so re-saving an
/// already-formatted body never doubles up the wrapping.
/// </summary>
public static partial class NewsBodyFormatter
{
    public static string AutoParagraph(string body)
    {
        var blocks = BlankLine().Split(body.Trim());
        var result = new StringBuilder();

        foreach (var block in blocks)
        {
            var trimmed = block.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (result.Length > 0)
            {
                result.Append('\n');
            }

            if (StartsWithBlockTag().IsMatch(trimmed))
            {
                result.Append(trimmed);
            }
            else
            {
                result.Append("<p>").Append(SingleNewLine().Replace(trimmed, "<br>")).Append("</p>");
            }
        }

        return result.ToString();
    }

    [GeneratedRegex(@"\n\s*\n+")]
    private static partial Regex BlankLine();

    [GeneratedRegex(@"\n")]
    private static partial Regex SingleNewLine();

    [GeneratedRegex(@"^<(p|ul|ol|h3|h4|img|iframe|figure)(?:[\s>]|$)", RegexOptions.IgnoreCase)]
    private static partial Regex StartsWithBlockTag();
}
