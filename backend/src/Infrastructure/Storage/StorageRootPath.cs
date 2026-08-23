namespace Infrastructure.Storage;

internal static class StorageRootPath
{
    // A relative RootPath (including the appsettings.json placeholder, which isn't absolute
    // either) resolves against the process's working directory — for the production API that's
    // the release directory itself (AppContext.BaseDirectory), which release.sh replaces
    // wholesale on every deploy (rm -rf api.old after moving api -> api.old). Uploaded files
    // silently landing there means every deploy quietly deletes them, with nothing failing until
    // a visitor hits a 404 — this is exactly what happened to EmbedStorage:RootPath before this
    // guard existed. Failing loudly at startup instead turns that into an immediate, obvious
    // deploy failure.
    //
    // Path.IsPathFullyQualified is platform-dependent: a production value like
    // "/opt/flatholmgulls/embeds" is NOT fully qualified on Windows (it's drive-relative), and a
    // local dev value like "D:/TestPhotos" is not on Linux. That's the correct behaviour for each
    // platform this actually runs on (Linux in production, Windows/macOS/Linux in local dev) —
    // just don't be surprised if a production value pasted into Windows user-secrets trips this.
    public static string Require(string sectionName, string? rootPath)
    {
        var trimmed = rootPath?.Trim();

        if (string.IsNullOrEmpty(trimmed) || !Path.IsPathFullyQualified(trimmed))
        {
            throw new InvalidOperationException(
                $"Missing or invalid '{sectionName}:RootPath'. Set the {sectionName}__RootPath " +
                "environment variable to an absolute path outside the release directory " +
                "(e.g. /opt/flatholmgulls/embeds), not a relative path or the appsettings.json placeholder.");
        }

        var fullPath = Path.GetFullPath(trimmed);
        var releaseDir = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

        // A path that is technically absolute but still lands inside the release directory
        // (e.g. a typo'd "/opt/flatholmgulls/api/embeds", plausible given the service's
        // WorkingDirectory is that same folder) would pass the check above yet get wiped by
        // release.sh exactly like the original relative-path bug — so reject it explicitly
        // rather than relying on operators remembering "outside the release directory" from a
        // comment.
        if (fullPath.Equals(releaseDir, StringComparison.Ordinal)
            || fullPath.StartsWith(releaseDir + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"'{sectionName}:RootPath' ('{fullPath}') is inside the release directory " +
                $"('{releaseDir}'), which gets replaced wholesale on every deploy. Point " +
                $"{sectionName}__RootPath at a directory outside it (e.g. /opt/flatholmgulls/embeds).");
        }

        // A well-formed path that the process can't actually write to (wrong owner, read-only
        // mount, a typo'd parent that doesn't exist and can't be created) previously only
        // surfaced on the first upload, from a scoped storage service's constructor — the same
        // "nothing fails until a real user hits it" problem this guard exists to close. Probing
        // here, at startup, catches that class of misconfiguration too.
        try
        {
            Directory.CreateDirectory(fullPath);
            var probeFile = Path.Combine(fullPath, $".startup-write-check-{Guid.NewGuid():N}");
            File.WriteAllBytes(probeFile, []);
            File.Delete(probeFile);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new InvalidOperationException(
                $"'{sectionName}:RootPath' ('{fullPath}') could not be created or written to. " +
                "Check that the directory exists and is writable by the service user.", ex);
        }

        return fullPath;
    }
}
