namespace Infrastructure.Storage;

internal static class StorageRootPath
{
    // A relative RootPath (including the appsettings.json placeholder, which isn't absolute
    // either) resolves against the process's working directory — for the production API that's
    // the release directory itself, which release.sh replaces wholesale on every deploy
    // (rm -rf api.old after moving api -> api.old). Uploaded files silently landing there means
    // every deploy quietly deletes them, with nothing failing until a visitor hits a 404 — this
    // is exactly what happened to EmbedStorage:RootPath before this guard existed. Failing loudly
    // at startup instead turns that into an immediate, obvious deploy failure.
    public static string Require(string sectionName, string? rootPath)
    {
        if (string.IsNullOrWhiteSpace(rootPath) || !Path.IsPathFullyQualified(rootPath))
        {
            throw new InvalidOperationException(
                $"Missing or invalid '{sectionName}:RootPath'. Set the {sectionName}__RootPath " +
                "environment variable to an absolute path outside the release directory " +
                "(e.g. /opt/flatholmgulls/embeds), not a relative path or the appsettings.json placeholder.");
        }

        return rootPath;
    }
}
