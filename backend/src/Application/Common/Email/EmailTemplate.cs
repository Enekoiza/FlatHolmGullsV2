namespace Application.Common.Email;

using System.Net;

/// <summary>
/// Table-based, CSS-inline HTML building blocks for outbound emails, styled to match the
/// public site (Flat Holm Gulls navy/parchment/rust palette). Table layout and inline CSS are
/// required here — email clients (Outlook in particular) don't support flexbox/grid or
/// external/`&lt;style&gt;` CSS reliably.
/// </summary>
public static class EmailTemplate
{
    private const string Navy = "#0d2430";
    private const string Parchment = "#e9dfca";
    private const string Cream = "#fbf7ee";
    private const string Rust = "#d8452a";
    private const string Ink = "#16282f";
    private const string Slate = "#54636a";
    private const string Mist = "#9fb9ba";
    private const string Line = "#ddd0b6";

    public static string Wrap(string preheader, string bodyHtml)
    {
        var encodedPreheader = WebUtility.HtmlEncode(preheader);
        return $"""
            <!DOCTYPE html>
            <html>
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"></head>
            <body style="margin:0;padding:0;background:{Parchment};font-family:Georgia,'Times New Roman',serif;">
              <div style="display:none;max-height:0;overflow:hidden;opacity:0;">{encodedPreheader}</div>
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:{Parchment};padding:32px 16px;">
                <tr>
                  <td align="center">
                    <table role="presentation" width="600" cellpadding="0" cellspacing="0" style="max-width:600px;width:100%;background:{Cream};border:1px solid {Line};border-radius:10px;overflow:hidden;">
                      <tr>
                        <td style="background:{Navy};padding:22px 28px;">
                          <span style="font-family:Georgia,'Times New Roman',serif;font-size:20px;font-weight:600;color:{Cream};">Flat Holm Gulls</span><br>
                          <span style="font-family:Arial,Helvetica,sans-serif;font-size:10.5px;letter-spacing:0.16em;text-transform:uppercase;color:{Mist};">Flat Holm Ringing Group</span>
                        </td>
                      </tr>
                      <tr>
                        <td style="padding:28px;font-family:Arial,Helvetica,sans-serif;font-size:14px;line-height:1.55;color:{Ink};">
                          {bodyHtml}
                        </td>
                      </tr>
                      <tr>
                        <td style="background:{Navy};padding:16px 28px;font-family:Arial,Helvetica,sans-serif;font-size:11.5px;color:{Mist};">
                          Flat Holm Gulls &middot; Flat Holm Ringing Group
                        </td>
                      </tr>
                    </table>
                  </td>
                </tr>
              </table>
            </body>
            </html>
            """;
    }

    public static string DetailTable(IEnumerable<(string Label, string Value)> rows)
    {
        var cells = string.Join(
            string.Empty,
            rows.Select(r =>
                $"""
                <tr>
                  <td style="padding:7px 0;border-bottom:1px solid {Line};font-size:12.5px;color:{Slate};white-space:nowrap;">{WebUtility.HtmlEncode(r.Label)}</td>
                  <td style="padding:7px 0 7px 16px;border-bottom:1px solid {Line};font-size:13.5px;color:{Ink};">{WebUtility.HtmlEncode(r.Value)}</td>
                </tr>
                """));

        return $"""
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin:18px 0;">
              {cells}
            </table>
            """;
    }

    public static string Button(string text, string url) =>
        $"""
        <table role="presentation" cellpadding="0" cellspacing="0" style="margin:22px 0;">
          <tr>
            <td style="background:{Rust};border-radius:8px;">
              <a href="{WebUtility.HtmlEncode(url)}" style="display:inline-block;padding:11px 22px;font-family:Arial,Helvetica,sans-serif;font-size:14px;font-weight:600;color:#ffffff;text-decoration:none;">{WebUtility.HtmlEncode(text)}</a>
            </td>
          </tr>
        </table>
        """;

    public static string SecondaryLink(string text, string url) =>
        $"""
        <p style="margin:18px 0 0;border-top:1px solid {Line};padding-top:14px;">
          <a href="{WebUtility.HtmlEncode(url)}" style="font-family:Arial,Helvetica,sans-serif;font-size:12.5px;color:{Slate};text-decoration:underline;">{WebUtility.HtmlEncode(text)}</a>
        </p>
        """;

    public static string Badge(string text, bool danger)
    {
        var background = danger ? Rust : "#2f7d8f";
        return $"""
            <span style="display:inline-block;padding:4px 10px;border-radius:999px;background:{background};font-family:Arial,Helvetica,sans-serif;font-size:11.5px;font-weight:600;color:#ffffff;">{WebUtility.HtmlEncode(text)}</span>
            """;
    }
}
