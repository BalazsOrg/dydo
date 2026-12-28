namespace DynaDocs.Services;

using DynaDocs.Utils;

internal static class DocsFolder
{
    /// <summary>The documentation root the dydo.json in <paramref name="projectRoot"/> names.</summary>
    internal static string RootOf(string projectRoot) =>
        Path.Combine(projectRoot, ConfigFileLocator.RootFolder(
            ConfigService.ReadFile(Path.Combine(projectRoot, ConfigFileLocator.FileName)).Structure.Root));

    public static string? Find(string startPath) =>
        Configured(startPath) is { } root && HasIndex(root) ? root : FindLegacy(startPath);

    /// <summary>The documentation root dydo.json names, when that folder is there but has no index.md, so <see cref="Find"/> passes it over.</summary>
    public static string? WithoutIndex(string startPath) =>
        Configured(startPath) is { } root && !HasIndex(root) ? root : null;

    private static string? Configured(string startPath) =>
        ConfigService.WithinRepositoryOf(startPath).FindConfigFile() is { } config && RootOf(Path.GetDirectoryName(config)!) is var root && Directory.Exists(root)
            ? root
            : null;

    private static bool HasIndex(string root) => File.Exists(Path.Combine(root, "index.md"));

    private static string? FindLegacy(string startPath)
    {
        var docsPath = Path.Combine(startPath, "docs");
        if (!Directory.Exists(docsPath)) return null;

        var indexPath = Directory.GetFiles(docsPath, "index.md", SearchOption.TopDirectoryOnly)
            .FirstOrDefault();
        if (indexPath != null) return docsPath;

        foreach (var subDir in Directory.GetDirectories(docsPath))
        {
            indexPath = Directory.GetFiles(subDir, "index.md", SearchOption.TopDirectoryOnly)
                .FirstOrDefault();
            if (indexPath != null) return subDir;
        }

        return null;
    }
}
