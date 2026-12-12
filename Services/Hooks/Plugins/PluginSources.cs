namespace DynaDocs.Services.Hooks.Plugins;

using System.Security.Cryptography;
using System.Text;

/// <summary>
/// A hook folder's C# library as its sources stand: its one project file, named <see cref="Library"/> from the project
/// root, and a fingerprint of what its build reads. Its last build recorded the files MSBuild read for it
/// (<see cref="Inputs"/>): every project the build reached, in any language and wherever it lies, with its project file,
/// its imports and its compiler's inputs. Each of them is seen by its last write and length, with what could become an
/// input without changing one: the source and project files in the hook folder and below it (<c>.cs</c>,
/// <c>.csproj</c>, <c>.props</c>, <c>.targets</c>; <c>bin</c>, <c>obj</c> and hidden entries left out), the files of an
/// input's kind beside an input of another project the build reached, and the MSBuild files the SDK imports from the
/// folders above each project (<c>Directory.Build.props</c>, <c>Directory.Build.targets</c>,
/// <c>Directory.Packages.props</c>). An edit, a new file or a removed one changes the fingerprint; a file the hooks write
/// beside their library does not. A folder with no project file, or with more than one, is broken.
/// </summary>
internal sealed class PluginSources
{
    /// <summary>The fingerprint of a build whose inputs changed while it ran: no sources match it, so they build again.</summary>
    public const string Unsettled = "unsettled";

    private const char Folder = '/';

    /// <summary>How paths compare here: ignoring case on Windows only.</summary>
    public static readonly StringComparer PathComparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static readonly HashSet<string> SourceExtensions = new(StringComparer.OrdinalIgnoreCase) { ".cs", ".csproj", ".props", ".targets" };
    private static readonly HashSet<string> BuildOutputs = new(StringComparer.OrdinalIgnoreCase) { "bin", "obj" };
    private static readonly string[] ImportedFromAbove = ["Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props"];

    private static readonly EnumerationOptions Listing = new()
    {
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
    };

    // Each file by its full path, as its last write and length; each folder watched for new inputs by its full path and a
    // trailing '/', as the names of the files in it of an input's kind.
    private readonly SortedDictionary<string, string> _seen;

    private PluginSources(string project, string library, IReadOnlyList<string> inputs, SortedDictionary<string, string> seen)
    {
        Project = project;
        Library = library;
        Inputs = inputs;
        _seen = seen;
        Fingerprint = FingerprintOf(seen);
    }

    public string Project { get; }

    public string Library { get; }

    /// <summary>The files MSBuild read for the library's last build, as full paths.</summary>
    public IReadOnlyList<string> Inputs { get; }

    public string Fingerprint { get; }

    /// <param name="inputs">The files MSBuild read for the library's last build; none before its first.</param>
    public static PluginSources Read(string folder, string projectRoot, IReadOnlyList<string> inputs)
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

        files.AddRange(inputs.Select(input => new FileInfo(input)));
        var reached = inputs.Where(IsProject).Select(input => Path.GetDirectoryName(input)!).Append(folder).ToList();
        files.AddRange(Above(reached).SelectMany(above => ImportedFromAbove.Select(name => new FileInfo(Path.Combine(above, name)))).Where(file => file.Exists));

        var seen = new SortedDictionary<string, string>(PathComparer);
        foreach (var file in files)
            seen[file.FullName] = file.Exists ? $"{file.LastWriteTimeUtc.Ticks}:{file.Length}" : "-";
        var beside = inputs.Where(input => !IsWithin(input, folder) && reached.Any(project => IsWithin(input, project)));
        foreach (var kinds in beside.GroupBy(input => Path.GetDirectoryName(input)!, PathComparer))
            seen[kinds.Key + Folder] = NamesIn(kinds.Key, new HashSet<string>(kinds.Select(input => Path.GetExtension(input)), StringComparer.OrdinalIgnoreCase));
        return new PluginSources(projects[0], Shown(projectRoot, projects[0]), inputs, seen);
    }

    /// <summary>
    /// Whether a build that started from <paramref name="before"/> and read <paramref name="read"/> (each file it read, by
    /// its full path, as the hash of its content then) built these sources: nothing seen before it changed since, every
    /// input seen first now holds what the build read, and every new file of an input's kind beside an input was read.
    /// </summary>
    public bool BuiltFrom(PluginSources before, IReadOnlyDictionary<string, string> read) =>
        _seen.All(seen => before._seen.TryGetValue(seen.Key, out var earlier) ? earlier == seen.Value : WasRead(seen.Key, seen.Value, read));

    // A file seen first after the build holds what the build read; a folder's new files of an input's kind were all read.
    private static bool WasRead(string key, string value, IReadOnlyDictionary<string, string> read)
    {
        if (!key.EndsWith(Folder))
            return read.TryGetValue(key, out var content) && content == HashOf(key);
        return value.Split(Folder, StringSplitOptions.RemoveEmptyEntries).All(name => read.ContainsKey(Path.Combine(key[..^1], name)));
    }

    /// <summary>The hex SHA-256 of <paramref name="content"/>, as <see cref="BuiltFrom"/> compares the files a build read.</summary>
    public static string HashOf(Stream content) => Convert.ToHexString(SHA256.HashData(content));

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

    /// <summary>Whether <paramref name="path"/> is <paramref name="directory"/> or lies below it.</summary>
    public static bool IsWithin(string path, string directory)
    {
        var root = Path.TrimEndingDirectorySeparator(directory);
        return PathComparer.Equals(Path.TrimEndingDirectorySeparator(path), root)
            || path.StartsWith(root + Path.DirectorySeparatorChar, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    private static string? HashOf(string file)
    {
        try
        {
            using var content = File.OpenRead(file);
            return HashOf(content);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool IsProject(string file) => Path.GetExtension(file).EndsWith("proj", StringComparison.OrdinalIgnoreCase);

    // Each folder from every project's own up to the filesystem root, as the SDK walks up for the files it imports.
    private static HashSet<string> Above(IEnumerable<string> projects)
    {
        var folders = new HashSet<string>(PathComparer);
        foreach (var project in projects)
        {
            var folder = project;
            while (folder != null && folders.Add(folder))
                folder = Path.GetDirectoryName(folder);
        }

        return folders;
    }

    // The files in a folder of the kinds of the inputs in it, by name.
    private static string NamesIn(string folder, HashSet<string> kinds)
    {
        try
        {
            return string.Join(Folder, new DirectoryInfo(folder).EnumerateFiles("*", Listing)
                .Where(file => kinds.Contains(file.Extension))
                .Select(file => file.Name)
                .Order(StringComparer.Ordinal));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "-";
        }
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

    private static string FingerprintOf(SortedDictionary<string, string> seen)
    {
        var text = new StringBuilder();
        foreach (var (key, value) in seen)
            text.Append(key).Append('\0').Append(value).Append('\n');
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    private static string Shown(string projectRoot, string path) => Path.GetRelativePath(projectRoot, path).Replace('\\', '/');
}
