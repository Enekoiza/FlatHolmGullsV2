namespace Infrastructure.Html;

using System.Linq;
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
        // POST /admin/news/photos and HTML embeds uploaded through POST /admin/news/embeds
        // (see below for why "img"/"iframe" are safe to allow: their src is constrained to
        // those same upload routes' output). No tables or inline scripts/styles, which the
        // library strips regardless.
        this.sanitizer.AllowedTags.Clear();
        foreach (var tag in new[] { "p", "br", "strong", "em", "u", "ul", "ol", "li", "a", "h3", "h4", "img", "iframe", "figure", "figcaption" })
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
                    return;
                }

                // A news post can carry several of these, and unlike the iframe branch (which
                // already forced this) nothing was making the browser defer offscreen photos —
                // every image loaded eagerly, full-resolution, on every anonymous page view.
                element.SetAttribute("loading", "lazy");
                element.SetAttribute("decoding", "async");
            }
            // "iframe" is allowed so an admin can embed a standalone HTML document (e.g. a map)
            // they've uploaded — the same "restrict src, drop otherwise" rule as img, plus a
            // sandbox this input can never override: allow-scripts only, deliberately without
            // allow-same-origin, so the embedded document runs in an opaque origin that cannot
            // read this site's cookies/localStorage/DOM even if the uploaded HTML itself turns
            // out to be malicious. Height/width are also forced rather than trusted, since an
            // attacker-controlled iframe size could otherwise be used to overlay page chrome.
            else if (element.TagName.Equals("iframe", StringComparison.OrdinalIgnoreCase))
            {
                var src = element.GetAttribute("src");
                if (src is null || !AllowedEmbedSrc().IsMatch(src))
                {
                    element.Remove();
                    return;
                }

                element.SetAttribute("sandbox", "allow-scripts");
                element.SetAttribute("loading", "lazy");
                element.SetAttribute("height", "480");
                element.SetAttribute("width", "100%");
                element.RemoveAttribute("style");
            }
            // An empty caption (e.g. the admin uploaded a photo but never typed one) would
            // otherwise leave a visible empty gap from the figcaption's own CSS margin.
            else if (element.TagName.Equals("figcaption", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(element.TextContent))
                {
                    element.Remove();
                }
            }
            // A figure only exists to caption an img/iframe — if that media element never
            // survives sanitizing (e.g. a hand-written src that fails the img/iframe checks
            // above), the figure would otherwise be left holding just a caption with nothing to
            // caption. Checked independently here (matching the same src regexes) rather than
            // relying on the img/iframe branches above having already run and removed it — this
            // sanitizer library's traversal order isn't a contract this code should depend on.
            else if (element.TagName.Equals("figure", StringComparison.OrdinalIgnoreCase))
            {
                // Strip empty captions *within this subtree* before deciding whether the figure
                // has real media, rather than trusting the standalone figcaption branch above to
                // have already run — this library visits parents before children, so a
                // hand-written <figcaption><img>...</figcaption> would still have its img present
                // (making hasPhoto wrongly true) if we didn't clean it up right here. This keeps
                // both invariants (no empty caption, no medialess figure) enforced together,
                // regardless of visit order.
                foreach (var figcaption in element.QuerySelectorAll("figcaption").ToList())
                {
                    if (string.IsNullOrWhiteSpace(figcaption.TextContent))
                    {
                        figcaption.Remove();
                    }
                }

                var hasPhoto = element.QuerySelectorAll("img")
                    .Any(img => img.GetAttribute("src") is { } src && AllowedPhotoSrc().IsMatch(src));
                var hasEmbed = element.QuerySelectorAll("iframe")
                    .Any(iframe => iframe.GetAttribute("src") is { } src && AllowedEmbedSrc().IsMatch(src));
                if (!hasPhoto && !hasEmbed)
                {
                    element.Remove();
                }
            }
        };
    }

    public string Sanitize(string html) => this.sanitizer.Sanitize(html);

    [GeneratedRegex(@"^/photos/[A-Za-z0-9_.-]+\.(?:jpe?g|png|webp)$", RegexOptions.IgnoreCase)]
    private static partial Regex AllowedPhotoSrc();

    [GeneratedRegex(@"^/embeds/[A-Za-z0-9_.-]+\.html$", RegexOptions.IgnoreCase)]
    private static partial Regex AllowedEmbedSrc();
}
