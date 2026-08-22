namespace Application.Features.News;

using System.Text.RegularExpressions;

/// <summary>
/// Finds the photo/embed file names a sanitized news body actually references, so the handlers
/// that delete or edit a news item can clean up the files that upload created — nothing else in
/// the app tracks that association (a photo/embed is just an anonymous file on disk once
/// uploaded, referenced only by whatever URL ended up in some news item's body).
/// </summary>
public static partial class NewsBodyAssets
{
    public static IReadOnlySet<string> ExtractPhotoNames(string body) => Extract(body, PhotoSrc());

    public static IReadOnlySet<string> ExtractEmbedNames(string body) => Extract(body, EmbedSrc());

    private static IReadOnlySet<string> Extract(string body, Regex pattern)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in pattern.Matches(body))
        {
            names.Add(match.Groups["name"].Value);
        }

        return names;
    }

    // Mirrors GanssHtmlSanitizer's AllowedPhotoSrc/AllowedEmbedSrc — every src that survives
    // sanitizing matches one of these shapes, so this only ever "finds" a name this app itself
    // generated, never an attacker-influenced string.
    [GeneratedRegex(@"src=[""']/photos/(?<name>[A-Za-z0-9_.-]+\.(?:jpe?g|png|webp))[""']", RegexOptions.IgnoreCase)]
    private static partial Regex PhotoSrc();

    [GeneratedRegex(@"src=[""']/embeds/(?<name>[A-Za-z0-9_.-]+\.html)[""']", RegexOptions.IgnoreCase)]
    private static partial Regex EmbedSrc();
}
