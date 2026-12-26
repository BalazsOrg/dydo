namespace DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// The folder every guard case allocates its project and scratch homes under, in-process and
/// spawned: the temp folder's real path, every symbolic link followed. Each case receives it
/// through its constructor; nothing points the process temp folder at it. dydo finds its config by
/// walking up from the working directory with no ceiling (<c>ConfigFileLocator.WalkUpForFile</c>),
/// and that walk starts from the real path off Windows and from the path as set on Windows. A
/// <c>dydo.json</c> on either walk above the temp folder would make <c>dydo init</c> refuse the
/// project and give a case run outside any project a foreign root to validate and write into, and
/// a temp folder that resolves to the filesystem root would put every fixture there. Setup refuses
/// both: a fixture is only ever allocated in a folder of its own under a real temp folder.
/// </summary>
internal static class FixtureRoot
{
    private const string ConfigFileName = "dydo.json";
    private const int MaxLinks = 40;

    // DYTEST's mutation runs point the temp folder into the checkout, below dydo's own dydo.json; there the system's own is used.
    private static readonly Lazy<string> Resolved = new(() =>
        Resolve(Environment.GetEnvironmentVariable("StrykerMutation") == "true" ? "/tmp" : System.IO.Path.GetTempPath()));

    /// <summary>
    /// The temp folder's real path. Throws when a dydo.json sits at or above it, or when it
    /// resolves to the filesystem root; every later read throws the same.
    /// </summary>
    public static string Path => Resolved.Value;

    private static string TempVariable => OperatingSystem.IsWindows() ? "TMP" : "TMPDIR";

    /// <summary>The real path of <paramref name="temp"/>, or a loud failure: a dydo.json above it, or the filesystem root.</summary>
    internal static string Resolve(string temp)
    {
        var foreign = ConfigsDeciding(temp).ToList();
        if (foreign.Count > 0)
            throw new InvalidOperationException(
                $"a dydo.json at {string.Join(" and ", foreign)} sits above the temp folder; run the tests with a {TempVariable} outside any dydo project");
        var real = RealPath(temp);
        // A root has no parent: "/" off Windows, a drive or a UNC share on Windows.
        if (Directory.GetParent(real) == null)
            throw new InvalidOperationException(
                $"the temp folder resolves to the filesystem root {real}; run the tests with a {TempVariable} that is a real folder");
        return real;
    }

    /// <summary>Every dydo.json at or above <paramref name="directory"/>, on its own path and on its real path.</summary>
    public static IEnumerable<string> ConfigsDeciding(string directory) =>
        ConfigsAtOrAbove(directory).Concat(ConfigsAtOrAbove(RealPath(directory))).Distinct();

    private static IEnumerable<string> ConfigsAtOrAbove(string directory)
    {
        for (var current = new DirectoryInfo(directory); current != null; current = current.Parent)
        {
            var config = System.IO.Path.Combine(current.FullName, ConfigFileName);
            if (File.Exists(config)) yield return config;
        }
    }

    /// <summary>
    /// <paramref name="path"/> as the OS resolves it: each component in turn, a symbolic link
    /// replaced by its target and walked again, and <c>..</c> taken from the real folder it follows.
    /// </summary>
    internal static string RealPath(string path)
    {
        var pending = new Stack<string>();
        var current = Push(System.IO.Path.IsPathRooted(path) ? path : System.IO.Path.Combine(Environment.CurrentDirectory, path), pending)!;
        var links = 0;
        while (pending.TryPop(out var part))
        {
            if (part == ".") continue;
            if (part == "..")
            {
                current = Directory.GetParent(current)?.FullName ?? current;
                continue;
            }
            var next = System.IO.Path.Combine(current, part);
            var target = System.IO.Path.Exists(next) ? new FileInfo(next).LinkTarget : null;
            if (target == null)
                current = next;
            else if (++links > MaxLinks)
                throw new IOException($"{path}: too many levels of symbolic links");
            else
                current = Push(target, pending) ?? current;
        }
        return current;
    }

    /// <summary>Pushes the components of <paramref name="path"/>, first on top; returns its root, or null when it is relative.</summary>
    private static string? Push(string path, Stack<string> pending)
    {
        var root = System.IO.Path.GetPathRoot(path);
        var parts = path[(root?.Length ?? 0)..].Split(
            [System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        for (var i = parts.Length - 1; i >= 0; i--) pending.Push(parts[i]);
        return string.IsNullOrEmpty(root) ? null : root;
    }

    /// <summary>A new, uniquely named folder under the root.</summary>
    public static string CreateFolder(string prefix) => CreateFolder(Path, prefix);

    /// <summary>A new, uniquely named folder in <paramref name="parent"/>.</summary>
    public static string CreateFolder(string parent, string prefix) =>
        Directory.CreateDirectory(System.IO.Path.Combine(parent, prefix + Guid.NewGuid().ToString("N")[..8])).FullName;
}
