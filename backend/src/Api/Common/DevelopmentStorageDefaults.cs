namespace Api.Common;

using System.Collections.ObjectModel;

/// <summary>
/// In Development, falls back to <c>.local-storage/</c> next to the solution when
/// PhotoStorage:RootPath / EmbedStorage:RootPath are not usable absolute paths, so the API starts
/// on any OS without per-machine setup. Explicit absolute paths (user-secrets, environment
/// variables) always win, and other environments are never touched: production must keep failing
/// loudly when the paths are missing (see StorageRootPath). The paths it applies are returned so
/// the caller can log them once logging is available.
/// </summary>
public static class DevelopmentStorageDefaults
{
    private const string SolutionFileName = "FlatHolmGulls.slnx";
    private const string LocalStorageDirectoryName = ".local-storage";

    private static readonly (string Key, string Directory)[] Entries =
    [
        ("PhotoStorage:RootPath", "photos"),
        ("EmbedStorage:RootPath", "embeds"),
    ];

    /// <summary>
    /// Applies the Development storage defaults to <paramref name="configuration"/>.
    /// </summary>
    /// <returns>
    /// The keys it overrode and the paths it used (empty when nothing was applied), so the caller
    /// can log them once logging is available.
    /// </returns>
    public static IReadOnlyDictionary<string, string> Apply(ConfigurationManager configuration, bool isDevelopment, string contentRootPath)
    {
        if (!isDevelopment)
        {
            return ReadOnlyDictionary<string, string>.Empty;
        }

        var solutionRoot = FindSolutionRoot(contentRootPath);
        if (solutionRoot is null)
        {
            return ReadOnlyDictionary<string, string>.Empty;
        }

        var applied = new Dictionary<string, string>();
        foreach (var (key, directory) in Entries)
        {
            var configured = configuration[key]?.Trim();
            if (string.IsNullOrEmpty(configured) || !Path.IsPathFullyQualified(configured))
            {
                applied[key] = Path.Combine(solutionRoot, LocalStorageDirectoryName, directory);
            }
        }

        if (applied.Count > 0)
        {
            configuration.AddInMemoryCollection(
                applied.Select(entry => new KeyValuePair<string, string?>(entry.Key, entry.Value)));
        }

        return applied;
    }

    private static string? FindSolutionRoot(string startPath)
    {
        for (var directory = new DirectoryInfo(startPath); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, SolutionFileName)))
            {
                return directory.FullName;
            }
        }

        return null;
    }
}
