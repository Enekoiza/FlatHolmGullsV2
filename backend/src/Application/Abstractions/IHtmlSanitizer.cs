namespace Application.Abstractions;

public interface IHtmlSanitizer
{
    /// <summary>
    /// Strips anything outside a short, public-facing-safe allowlist (paragraphs, line breaks,
    /// basic emphasis, lists, headings, and links forced to rel="noopener noreferrer"). Used
    /// wherever admin-authored content is rendered to anonymous visitors, so a compromised admin
    /// account — or a careless copy/paste — can never become stored XSS.
    /// </summary>
    string Sanitize(string html);
}
