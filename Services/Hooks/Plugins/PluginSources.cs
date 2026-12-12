namespace DynaDocs.Services.Hooks.Plugins;

using System.Security.Cryptography;
using System.Text;

/// <summary>
/// A hook folder's C# library as its sources stand: its one project file, named <see cref="Library"/> from the project
/// root, and a fingerprint of its build's inputs, each one's path, last write and length. The inputs are every source and
/// project file in the folder and below it (<c>.cs</c>, <c>.csproj</c>, <c>.props</c>, <c>.targets</c>; <c>bin</c>,
/// <c>obj</c> and hidden entries left out), and the MSBuild files the SDK imports from the folders above it up to the
/// project root (<c>Directory.Build.props</c>, <c>Directory.Build.targets</c>, <c>Directory.Packages.props</c>); and the
/// same for every project the library's project reaches through <c>ProjectReference</c>, wherever it lies. An edit, a new
/// file or a removed one changes it; a file the hooks write beside their library does not. A folder with no project file,
/// or with more than one, is broken.
/// </summary>
internal sealed record PluginSources(string Project, string Library, string Fingerprint)
{
    private static readonly HashSet<string> SourceExtensions = new(StringComparer.OrdinalIgnoreCase) { ".cs", ".csproj", ".props", ".targets" };
    private static readonly HashSet<string> BuildOutputs = new(StringComparer.OrdinalIgnoreCase) { "bin", "obj" };
    private static readonly string[] ImportedFromAbove = ["Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props"];
    private static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static readonly EnumerationOptions Listing = new()
    {
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
    };

    public static PluginSources Read(string folder, string projectRoot)
    {
        var files = new List<FileInfo>();
        Collect(new DirectoryInfo(folder), files);
        var projects = files
            .Where(file => file.Extension.Equals(".csproj", StringComparison.OrdinalIgnoreCase) && Path.GetDirectoryName(file.FullName) == folder)
            .Select(file => file.FullName)
            .ToList();
        var shown = Shown(projectRoot, folder);
        if (projects.Count != 1)
        {
            throw new HookFailedException(projects.Count == 0
                ? $"{shown} holds no C# project (*.csproj) to build its plugins from"
                : $"{shown} holds {projects.Count} C# projects ({string.Join(", ", projects.Select(Path.GetFileName).Order(StringComparer.Ordinal))}); its plugins are built from one");
        }

        foreach (var directory in (string[])[Path.GetDirectoryName(folder)!, projectRoot])
            files.AddRange(ImportedFrom(directory));
        foreach (var referenced in ReferencedFrom(projects[0]))
            CollectReferenced(referenced, projectRoot, files);
        return new PluginSources(projects[0], Shown(projectRoot, projects[0]), FingerprintOf(files));
    }

    // Every project the library's project reaches through ProjectReference, its references' references included, read
    // from the project files; a reference spelled with an MSBuild property or a wildcard cannot be read so, and is not
    // followed.
    private static List<string> ReferencedFrom(string project)
    {
        var reached = new HashSet<string>(PathComparer) { project };
        var pending = new Queue<string>([project]);
        while (pending.TryDequeue(out var next))
        {
            foreach (var reference in ProjectReferences.Of(next).Where(reached.Add))
                pending.Enqueue(reference);
        }

        reached.Remove(project);
        return [.. reached];
    }

    // A referenced project's own folder and below it, and the MSBuild files above it up to the project root when it lies
    // under the root.
    private static void CollectReferenced(string project, string projectRoot, List<FileInfo> files)
    {
        var directory = new DirectoryInfo(Path.GetDirectoryName(project)!);
        if (!directory.Exists)
            return;
        Collect(directory, files);
        for (var above = directory.Parent; above != null && IsWithin(above.FullName, projectRoot); above = above.Parent)
            files.AddRange(ImportedFrom(above.FullName));
    }

    private static IEnumerable<FileInfo> ImportedFrom(string directory) =>
        ImportedFromAbove.Select(name => new FileInfo(Path.Combine(directory, name))).Where(input => input.Exists);

    private static bool IsWithin(string directory, string root) =>
        PathComparer.Equals(Path.TrimEndingDirectorySeparator(directory), Path.TrimEndingDirectorySeparator(root))
        || directory.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar,
            OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);

    /// <summary>The library as the agent is shown it, its project when the folder holds one, else the folder; never throws.</summary>
    public static string ShownLibrary(string folder, string projectRoot)
    {
        try
        {
            if (Directory.GetFiles(folder, "*.csproj") is [var project])
                return Shown(projectRoot, project);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The folder is shown instead.
        }

        return Shown(projectRoot, folder);
    }

    private static void Collect(DirectoryInfo directory, List<FileInfo> files)
    {
        foreach (var entry in directory.EnumerateFileSystemInfos("*", Listing))
        {
            if (entry is DirectoryInfo inner)
            {
                if (!BuildOutputs.Contains(inner.Name))
                    Collect(inner, files);
            }
            else if (SourceExtensions.Contains(entry.Extension))
            {
                files.Add((FileInfo)entry);
            }
        }
    }

    private static string FingerprintOf(List<FileInfo> files)
    {
        var text = new StringBuilder();
        foreach (var file in files.DistinctBy(file => file.FullName, PathComparer).OrderBy(file => file.FullName, StringComparer.Ordinal))
            text.Append(file.FullName).Append('\0').Append(file.LastWriteTimeUtc.Ticks).Append('\0').Append(file.Length).Append('\n');
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static string Shown(string projectRoot, string path) => Path.GetRelativePath(projectRoot, path).Replace('\\', '/');
}
