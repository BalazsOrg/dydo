namespace DynaDocs.Tests.Integration.GuardHook;

internal static class FixtureRoot
{
    private const string ConfigFileName = "dydo.json";
    private const int MaxLinks = 40;

    private static readonly Lazy<string> Resolved = new(() =>
        Resolve(Environment.GetEnvironmentVariable("StrykerMutation") == "true" ? "/tmp" : System.IO.Path.GetTempPath()));

    public static string Path => Resolved.Value;

    private static string TempVariable => OperatingSystem.IsWindows() ? "TMP" : "TMPDIR";

    internal static string Resolve(string temp)
    {
        var foreign = ConfigsDeciding(temp).ToList();
        if (foreign.Count > 0)
            throw new InvalidOperationException(
                $"a dydo.json at {string.Join(" and ", foreign)} sits above the temp folder; run the tests with a {TempVariable} outside any dydo project");
        var real = RealPath(temp);
        if (Directory.GetParent(real) == null)
            throw new InvalidOperationException(
                $"the temp folder resolves to the filesystem root {real}; run the tests with a {TempVariable} that is a real folder");
        return real;
    }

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

    private static string? Push(string path, Stack<string> pending)
    {
        var root = System.IO.Path.GetPathRoot(path);
        var parts = path[(root?.Length ?? 0)..].Split(
            [System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
        for (var i = parts.Length - 1; i >= 0; i--) pending.Push(parts[i]);
        return string.IsNullOrEmpty(root) ? null : root;
    }

    public static string CreateFolder(string prefix) => CreateFolder(Path, prefix);

    public static string CreateFolder(string parent, string prefix) =>
        Directory.CreateDirectory(System.IO.Path.Combine(parent, prefix + Guid.NewGuid().ToString("N")[..8])).FullName;
}
