namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

internal static class DocsFolder
{
    /// <summary>The documentation root the dydo.json in <paramref name="projectRoot"/> names.</summary>
    internal static string RootOf(string projectRoot) =>
        Path.Combine(projectRoot, ConfigFileLocator.RootFolder(Structure(Path.Combine(projectRoot, ConfigFileLocator.FileName)).Root));

    /// <summary>
    /// The folder of the project's docs: the one dydo.json sets, or docs/ when it names none and the default cannot be used. Null
    /// when there is none, also when the one it names cannot be used (<see cref="Problem"/>), so no command turns to another.
    /// </summary>
    public static string? Find(string startPath)
    {
        if (ConfigFile(startPath) is { } config)
            return FindInProject(Path.GetDirectoryName(config)!, Structure(config));
        return FindInProject(ProjectDirectory(startPath), new StructureConfig());
    }

    internal static string? FindInProject(string project, StructureConfig structure)
    {
        var root = Path.Combine(project, ConfigFileLocator.RootFolder(structure.Root));
        if (File.Exists(IndexOf(root))) return root;
        return structure.NamesRoot ? null : FindLegacy(project);
    }

    /// <summary>The docs folder dydo.json names, when it is there and has no index.md yet.</summary>
    public static string? WithoutIndex(string startPath) =>
        ConfigFile(startPath) is { } config && Missing(config) == IndexOf(Root(config)) ? Root(config) : null;

    /// <summary>Why the docs folder dydo.json names cannot be used, what follows (<paramref name="consequence"/>) and the cure, or null.</summary>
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

    // What is not there: the folder dydo.json names, or its index.md. Only a folder it names can be missing: a project that names
    // none may keep its docs in docs/ and have a dydo/ for dydo's own state.
    private static string? Missing(string config)
    {
        if (!Structure(config).NamesRoot)
            return null;
        if (!Directory.Exists(Root(config)))
            return Root(config);
        return File.Exists(IndexOf(Root(config))) ? null : IndexOf(Root(config));
    }

    private static string Root(string config) => RootOf(Path.GetDirectoryName(config)!);

    private static string? ConfigFile(string startPath) => ConfigService.WithinRepositoryOf(startPath).FindConfigFile();

    private static StructureConfig Structure(string configFile) => ConfigService.ReadFile(configFile).Structure;

    private static string IndexOf(string root) => Path.Combine(root, "index.md");

    internal static void RequireWritableRoot(string root)
    {
        var project = ProjectDirectory(Environment.CurrentDirectory);
        var relative = Path.GetRelativePath(project, root);
        if (!PathContainment.Within(root, project) ||
            !PathContainment.Same(PathContainment.Real(root), Path.Combine(PathContainment.Real(project), relative)))
            throw new InvalidDataException($"Refusing to write through a link or outside {project}: {root}");
    }

    internal static string ProjectDirectory(string start)
    {
        if (ConfigFile(start) is { } config) return Path.GetDirectoryName(config)!;
        for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
            if (ConfigService.IsIndependentRepository(dir.FullName)) return dir.FullName;
        return start;
    }

    private static string? FindLegacy(string startPath)
    {
        var docsPath = Path.Combine(startPath, "docs");
        if (!Directory.Exists(docsPath)) return null;

        var indexPath = Directory.GetFiles(docsPath, "index.md", SearchOption.TopDirectoryOnly)
            .FirstOrDefault();
        if (indexPath != null) return docsPath;

        var roots = Directory.GetDirectories(docsPath).Where(dir => File.Exists(IndexOf(dir))).ToArray();
        if (roots.Length > 1)
            throw new InvalidDataException($"Ambiguous docs folders: {string.Join(", ", roots)}. Set structure.root in dydo.json.");
        return roots.SingleOrDefault();
    }
}
