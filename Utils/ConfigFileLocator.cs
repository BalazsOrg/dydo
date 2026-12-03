namespace DynaDocs.Utils;

internal static class ConfigFileLocator
{
    internal const string FileName = "dydo.json";
    internal const string DefaultRoot = "dydo";

    internal static string? WalkUpForFile(string startDir, string fileName)
    {
        var dir = startDir;
        while (!string.IsNullOrEmpty(dir))
        {
            var candidate = Path.Combine(dir, fileName);
            if (File.Exists(candidate))
                return candidate;

            var parent = Directory.GetParent(dir);
            if (parent == null)
                break;

            dir = parent.FullName;
        }
        return null;
    }

    internal static string? FindProjectRoot(string? startPath = null)
    {
        var config = WalkUpForFile(startPath ?? Environment.CurrentDirectory, FileName);
        return config == null ? null : Path.GetDirectoryName(config);
    }

    /// <summary>
    /// The documentation root the dydo.json in <paramref name="projectRoot"/> names; an empty root
    /// means the default. A dydo.json that cannot be read or parsed throws, as in
    /// <see cref="Services.ConfigService.Parse"/>, rather than falling back to the default root.
    /// </summary>
    internal static string GetDydoRoot(string projectRoot)
    {
        var root = Path.Combine(projectRoot, RootFolder(Services.ConfigService.ReadFile(Path.Combine(projectRoot, FileName)).Structure.Root));
        return FileInTheWay(root) is { } file
            ? throw new InvalidDataException($"dydo.json structure.root runs through a file, not a folder: {file}")
            : root;
    }

    /// <summary>
    /// The file standing where <paramref name="folder"/> or a folder above it should be: the
    /// nearest existing one of them, when it is a file. Lookups through it fail as missing.
    /// </summary>
    internal static string? FileInTheWay(string folder)
    {
        for (var path = folder; !string.IsNullOrEmpty(path); path = Path.GetDirectoryName(path))
        {
            if (Directory.Exists(path)) return null;
            if (File.Exists(path)) return path;
        }
        return null;
    }

    /// <summary>The folder a <c>structure.root</c> names: an empty root means the default.</summary>
    internal static string RootFolder(string root) => root is { Length: > 0 } ? root : DefaultRoot;
}
