namespace Infrastructure.Html;

using AngleSharp.Dom;
using Ganss.Xss;

public sealed class GanssHtmlSanitizer : Application.Abstractions.IHtmlSanitizer
{
    private readonly Ganss.Xss.HtmlSanitizer sanitizer;

    public GanssHtmlSanitizer()
    {
        this.sanitizer = new Ganss.Xss.HtmlSanitizer();

        // News bodies are admin-authored but rendered to every anonymous visitor — this
        // allowlist covers ordinary prose formatting only. No images, tables, or scripts/styles,
        // which the library strips regardless.
        this.sanitizer.AllowedTags.Clear();
        foreach (var tag in new[] { "p", "br", "strong", "em", "u", "ul", "ol", "li", "a", "h3", "h4" })
        {
            this.sanitizer.AllowedTags.Add(tag);
        }

        this.sanitizer.AllowedAttributes.Clear();
        this.sanitizer.AllowedAttributes.Add("href");

        // A link opened from admin-authored content must never be able to reach back into this
        // window (tabnabbing) — enforced here rather than trusted from the input.
        this.sanitizer.PostProcessNode += (_, args) =>
        {
            if (args.Node is IElement element && element.TagName.Equals("a", StringComparison.OrdinalIgnoreCase))
            {
                element.SetAttribute("rel", "noopener noreferrer");
                element.SetAttribute("target", "_blank");
            }
        };
    }

    public string Sanitize(string html) => this.sanitizer.Sanitize(html);
}
