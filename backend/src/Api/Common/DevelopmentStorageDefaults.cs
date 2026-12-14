namespace Api.Common;

/// <summary>
/// In Development, falls back to <c>.local-storage/</c> next to the solution when
/// PhotoStorage:RootPath / EmbedStorage:RootPath are not usable absolute paths, so the API starts
/// on any OS without per-machine setup. Explicit absolute paths (user-secrets, environment
/// variables) always win, and other environments are never touched: production must keep failing
/// loudly when the paths are missing (see StorageRootPath).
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

    public static void Apply(ConfigurationManager configuration, bool isDevelopment, string contentRootPath)
    {
        if (!isDevelopment)
        {
            return;
        }

        var solutionRoot = FindSolutionRoot(contentRootPath);
        if (solutionRoot is null)
        {
            return;
        }

        var overrides = new Dictionary<string, string?>();
        foreach (var (key, directory) in Entries)
        {
            var configured = configuration[key]?.Trim();
            if (string.IsNullOrEmpty(configured) || !Path.IsPathFullyQualified(configured))
            {
                overrides[key] = Path.Combine(solutionRoot, LocalStorageDirectoryName, directory);
            }
        }

        if (overrides.Count > 0)
        {
            configuration.AddInMemoryCollection(overrides);
        }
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
