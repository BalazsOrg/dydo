namespace DynaDocs.Tests.Integration.GuardHook;

using System.Runtime.ExceptionServices;

/// <summary>
/// The folder every guard case allocates its project and scratch homes under, in-process and
/// spawned: the temp folder's real path, every symbolic link followed. dydo finds its config by
/// walking up from the working directory with no ceiling (<c>ConfigFileLocator.WalkUpForFile</c>),
/// and that walk starts from the real path off Windows and from the path as set on Windows. A
/// <c>dydo.json</c> on either walk above the temp folder would make <c>dydo init</c> refuse the
/// project and give a case run outside any project a foreign root to validate and write into, so
/// setup refuses such a temp folder: a fixture is never allocated outside it.
/// </summary>
internal static class FixtureRoot
{
    private const string ConfigFileName = "dydo.json";
    private const int MaxLinks = 40;

    private static readonly Lazy<string> Resolved = new(() => Resolve(System.IO.Path.GetTempPath()));

    [ThreadStatic] private static string? _redirected;

    /// <summary>The temp folder's real path. Throws when a dydo.json sits at or above it.</summary>
    public static string Path => Resolved.Value;

    private static string Root => _redirected ?? Path;

    private static string TempVariable => OperatingSystem.IsWindows() ? "TMP" : "TMPDIR";

    /// <summary>The real path of <paramref name="temp"/>, or a loud failure naming each dydo.json above it.</summary>
    internal static string Resolve(string temp)
    {
        var foreign = ConfigsDeciding(temp).ToList();
        if (foreign.Count > 0)
            throw new InvalidOperationException(
                $"a dydo.json at {string.Join(" and ", foreign)} sits above the temp folder; run the tests with a {TempVariable} outside any dydo project");
        return RealPath(temp);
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
    public static string CreateFolder(string prefix) =>
        Directory.CreateDirectory(System.IO.Path.Combine(Root, prefix + Guid.NewGuid().ToString("N")[..8])).FullName;

    /// <summary>
    /// Points the process temp folder at the root until disposed, so a base class that allocates
    /// under <see cref="System.IO.Path.GetTempPath"/> allocates under the root.
    /// </summary>
    public static IDisposable AsTempFolder() => new TempFolder(TempVariable, Root);

    /// <summary>Allocates this thread's cases under <paramref name="root"/> until disposed: the seam a proof of a failing setup uses.</summary>
    internal static IDisposable RedirectedTo(string root)
    {
        _redirected = root;
        return new Redirect();
    }

    private sealed class Redirect : IDisposable
    {
        public void Dispose() => _redirected = null;
    }

    /// <summary>
    /// Set in a field initializer and disposed in the constructor body. A base constructor that
    /// throws never reaches that body, and xUnit disposes no instance whose constructor threw, so
    /// the first exception thrown on this thread while the folder is in force restores it as well.
    /// </summary>
    private sealed class TempFolder : IDisposable
    {
        private readonly string _name;
        private readonly string? _saved;
        private readonly int _thread = Environment.CurrentManagedThreadId;
        private bool _restored;

        public TempFolder(string name, string value)
        {
            _name = name;
            _saved = Environment.GetEnvironmentVariable(name);
            AppDomain.CurrentDomain.FirstChanceException += RestoreOnThrow;
            Environment.SetEnvironmentVariable(name, value);
        }

        private void RestoreOnThrow(object? sender, FirstChanceExceptionEventArgs e)
        {
            if (Environment.CurrentManagedThreadId == _thread) Dispose();
        }

        public void Dispose()
        {
            if (_restored) return;
            _restored = true;
            AppDomain.CurrentDomain.FirstChanceException -= RestoreOnThrow;
            Environment.SetEnvironmentVariable(_name, _saved);
        }
    }
}
