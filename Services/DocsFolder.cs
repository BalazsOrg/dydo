namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

internal static class DocsFolder
{
    /// <summary>The documentation root the dydo.json in <paramref name="projectRoot"/> names.</summary>
    internal static string RootOf(string projectRoot) =>
        Path.Combine(projectRoot, ConfigFileLocator.RootFolder(Structure(Path.Combine(projectRoot, ConfigFileLocator.FileName)).Root));

    /// <summary>
    /// The folder of the project's docs: the one dydo.json sets, or docs/ when it names none. Null when there is none, also when
    /// the one it sets cannot be used (<see cref="Problem"/>), so no command works on a folder nobody named.
    /// </summary>
    public static string? Find(string startPath)
    {
        if (ConfigFile(startPath) is not { } config)
            return FindLegacy(startPath);
        if (File.Exists(IndexOf(Root(config))))
            return Root(config);
        return Missing(config) == null ? FindLegacy(startPath) : null;
    }

    /// <summary>The docs folder dydo.json sets, when it is there and has no index.md yet.</summary>
    public static string? WithoutIndex(string startPath) =>
        ConfigFile(startPath) is { } config && Directory.Exists(Root(config)) && !File.Exists(IndexOf(Root(config))) ? Root(config) : null;

    /// <summary>Why the docs folder dydo.json sets cannot be used, what follows (<paramref name="consequence"/>) and the cure, or null.</summary>
    public static string? Problem(string startPath, string consequence)
    {
        if (ConfigFile(startPath) is not { } config || Missing(config) is not { } missing)
            return null;
        var path = PathUtils.NormalizePath(Path.GetRelativePath(Path.GetDirectoryName(config)!, missing));
        return missing == Root(config)
            ? $"There is no folder {path}/, so {consequence}: dydo.json names it for the docs. "
                + "Create it with an index.md, or correct structure.root in dydo.json, and run this again."
            : $"{path} is missing, so {consequence}: dydo.json names that folder for the docs. "
                + "Add the file, for example with 'dydo index', and run this again.";
    }

    // What is not there: the folder dydo.json names, or the index.md of the folder. A default folder that is not there is no fault.
    private static string? Missing(string config)
    {
        if (!Directory.Exists(Root(config)))
            return Structure(config).NamesRoot ? Root(config) : null;
        return File.Exists(IndexOf(Root(config))) ? null : IndexOf(Root(config));
    }

    private static string Root(string config) => RootOf(Path.GetDirectoryName(config)!);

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
