namespace DynaDocs.Services;

using DynaDocs.Utils;

/// <summary>
/// Where a project's documentation lives: the folder its dydo.json's <c>structure.root</c> names,
/// or a legacy <c>docs/</c> folder when there is no dydo.json. Reading the root goes through
/// <see cref="ConfigService.ReadFile"/>, so a dydo.json that is malformed throws rather than
/// falling back to the default root.
/// </summary>
internal static class DocsFolder
{
    /// <summary>The documentation root the dydo.json in <paramref name="projectRoot"/> names.</summary>
    internal static string RootOf(string projectRoot) =>
        Path.Combine(projectRoot, ConfigFileLocator.RootFolder(
            ConfigService.ReadFile(Path.Combine(projectRoot, ConfigFileLocator.FileName)).Structure.Root));

    public static string? Find(string startPath)
    {
        var projectRoot = ConfigFileLocator.FindProjectRoot(startPath);

        if (projectRoot != null)
        {
            var dydoRoot = RootOf(projectRoot);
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
