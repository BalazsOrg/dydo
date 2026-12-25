namespace DynaDocs.Services;

using DynaDocs.Utils;

internal static class DocsFolder
{
    /// <summary>The documentation root the dydo.json in <paramref name="projectRoot"/> names.</summary>
    internal static string RootOf(string projectRoot) =>
        Path.Combine(projectRoot, ConfigFileLocator.RootFolder(
            ConfigService.ReadFile(Path.Combine(projectRoot, ConfigFileLocator.FileName)).Structure.Root));

    public static string? Find(string startPath)
    {
        var config = ConfigService.WithinRepositoryOf(startPath).FindConfigFile();

        if (config != null)
        {
            var dydoRoot = RootOf(Path.GetDirectoryName(config)!);
            if (Directory.Exists(dydoRoot) && File.Exists(Path.Combine(dydoRoot, "index.md")))
                return dydoRoot;
        }

        return FindLegacy(startPath);
    }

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
