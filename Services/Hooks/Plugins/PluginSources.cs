namespace DynaDocs.Services.Hooks.Plugins;

using System.Security.Cryptography;
using System.Text;

/// <summary>
/// A hook folder's C# library as its sources stand: its one project file, named <see cref="Library"/> from the project
/// root, and a fingerprint of every source and project file in the folder and below it (<c>.cs</c>, <c>.csproj</c>,
/// <c>.props</c>, <c>.targets</c>; <c>bin</c>, <c>obj</c> and hidden entries left out): each one's path, last write and
/// length. An edit, a new file or a removed one changes it; a file the hooks write beside their library does not.
/// A folder with no project file, or with more than one, is broken.
/// </summary>
internal sealed record PluginSources(string Project, string Library, string Fingerprint)
{
    private static readonly HashSet<string> SourceExtensions = new(StringComparer.OrdinalIgnoreCase) { ".cs", ".csproj", ".props", ".targets" };
    private static readonly HashSet<string> BuildOutputs = new(StringComparer.OrdinalIgnoreCase) { "bin", "obj" };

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
        return projects.Count switch
        {
            0 => throw new HookFailedException($"{shown} holds no C# project (*.csproj) to build its plugins from"),
            1 => new PluginSources(projects[0], Shown(projectRoot, projects[0]), FingerprintOf(files)),
            _ => throw new HookFailedException(
                $"{shown} holds {projects.Count} C# projects ({string.Join(", ", projects.Select(Path.GetFileName).Order(StringComparer.Ordinal))}); its plugins are built from one"),
        };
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
        foreach (var file in files.OrderBy(file => file.FullName, StringComparer.Ordinal))
            text.Append(file.FullName).Append('\0').Append(file.LastWriteTimeUtc.Ticks).Append('\0').Append(file.Length).Append('\n');
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static string Shown(string projectRoot, string path) => Path.GetRelativePath(projectRoot, path).Replace('\\', '/');
}
