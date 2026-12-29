namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

internal static class DocsFolder
{
    /// <summary>The documentation root the dydo.json in <paramref name="projectRoot"/> names.</summary>
    internal static string RootOf(string projectRoot) =>
        Path.Combine(projectRoot, ConfigFileLocator.RootFolder(Structure(Path.Combine(projectRoot, ConfigFileLocator.FileName)).Root));

    public static string? Find(string startPath) =>
        ConfigFile(startPath) is { } config && RootOf(Path.GetDirectoryName(config)!) is var root && File.Exists(IndexOf(root))
            ? root
            : FindLegacy(startPath);

    /// <summary>
    /// What is not there of the docs folder dydo.json sets: the folder it names, or the index.md of the folder. <see cref="Find"/>
    /// passes such a folder over. A default folder that is not there is no fault.
    /// </summary>
    public static string? Missing(string startPath)
    {
        if (ConfigFile(startPath) is not { } config)
            return null;
        var root = RootOf(Path.GetDirectoryName(config)!);
        if (!Directory.Exists(root))
            return Structure(config).NamesRoot ? root : null;
        return File.Exists(IndexOf(root)) ? null : IndexOf(root);
    }

    private static string? ConfigFile(string startPath) => ConfigService.WithinRepositoryOf(startPath).FindConfigFile();

    private static StructureConfig Structure(string configFile) => ConfigService.ReadFile(configFile).Structure;

    private static string IndexOf(string root) => Path.Combine(root, "index.md");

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
