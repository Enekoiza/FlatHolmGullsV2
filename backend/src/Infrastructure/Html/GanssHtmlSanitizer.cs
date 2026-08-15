namespace Infrastructure.Html;

using System.Text.RegularExpressions;
using AngleSharp.Dom;
using Ganss.Xss;

public sealed partial class GanssHtmlSanitizer : Application.Abstractions.IHtmlSanitizer
{
    private readonly Ganss.Xss.HtmlSanitizer sanitizer;

    public GanssHtmlSanitizer()
    {
        this.sanitizer = new Ganss.Xss.HtmlSanitizer();

        // News bodies are admin-authored but rendered to every anonymous visitor — this
        // allowlist covers ordinary prose formatting plus images uploaded through
        // POST /admin/news/photos (see below for why "img" is safe to allow: its src is
        // constrained to that same upload route's output). No tables or scripts/styles, which
        // the library strips regardless.
        this.sanitizer.AllowedTags.Clear();
        foreach (var tag in new[] { "p", "br", "strong", "em", "u", "ul", "ol", "li", "a", "h3", "h4", "img" })
        {
            this.sanitizer.AllowedTags.Add(tag);
        }

        this.sanitizer.AllowedAttributes.Clear();
        this.sanitizer.AllowedAttributes.Add("href");
        this.sanitizer.AllowedAttributes.Add("src");
        this.sanitizer.AllowedAttributes.Add("alt");

        this.sanitizer.PostProcessNode += (_, args) =>
        {
            if (args.Node is not IElement element)
            {
                return;
            }

            // A link opened from admin-authored content must never be able to reach back into
            // this window (tabnabbing) — enforced here rather than trusted from the input.
            if (element.TagName.Equals("a", StringComparison.OrdinalIgnoreCase))
            {
                element.SetAttribute("rel", "noopener noreferrer");
                element.SetAttribute("target", "_blank");
            }
            // "img" is allowed above so an admin can embed a photo they've uploaded, but that
            // must never become a general-purpose "point at any URL" tag — an external src would
            // leak every visitor's IP/referrer to a third party the admin doesn't control, and a
            // same-origin-but-wrong-path src could be used to probe the filesystem through
            // whatever GET /photos/{name} resolves to. Only a src that is exactly this app's own
            // upload output (a "/photos/{name}" relative path with a recognised image extension)
            // survives; anything else drops the whole element rather than leaving a broken image
            // or, worse, an attribute an attacker fully controls.
            else if (element.TagName.Equals("img", StringComparison.OrdinalIgnoreCase))
            {
                var src = element.GetAttribute("src");
                if (src is null || !AllowedPhotoSrc().IsMatch(src))
                {
                    element.Remove();
                }
            }
        };
    }

    public string Sanitize(string html) => this.sanitizer.Sanitize(html);

    [GeneratedRegex(@"^/photos/[A-Za-z0-9_.-]+\.(?:jpe?g|png|webp)$", RegexOptions.IgnoreCase)]
    private static partial Regex AllowedPhotoSrc();
}
