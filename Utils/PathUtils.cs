namespace DynaDocs.Utils;

using System.Text.RegularExpressions;

public static partial class PathUtils
{
    private static readonly HashSet<string> ExemptFiles = ["CLAUDE.md", ".gitkeep"];

    public static bool IsKebabCase(string name) =>
        ExemptFiles.Contains(name) || IsKebabCaseSegment(Path.GetFileNameWithoutExtension(name));

    internal static bool IsKebabCaseSegment(string name)
    {
        if (name.StartsWith('_')) name = name[1..];
        return KebabCaseRegex().IsMatch(name);
    }

    internal static string? SuggestFileName(string name)
    {
        var stem = Path.GetFileNameWithoutExtension(name);
        var converted = ToKebabCase(stem.Replace('&', '-')).Replace(".-", "-");
        var candidate = (stem.StartsWith('_') ? "_" : "") + converted + ".md";
        return candidate.Length <= 255 && IsKebabCase(candidate) && !WindowsDeviceRegex().IsMatch(candidate)
            ? candidate : null;
    }

    public static string ToKebabCase(string input)
    {
        var result = input.Replace(' ', '-');
        result = result.Replace('_', '-');
        result = PascalCaseRegex().Replace(result, "$1-$2");
        result = result.ToLowerInvariant();
        result = MultipleHyphensRegex().Replace(result, "-");
        result = result.Trim('-');
        return result;
    }

    public static string NormalizePath(string path)
    {
        return path.Replace('\\', '/');
    }

    public static string CollapseRelativeSegments(string path) =>
        CollapseRelativeSegments(path, OperatingSystem.IsWindows());

    internal static string CollapseRelativeSegments(string path, bool windows)
    {
        var p = path.Replace('\\', '/');

        var prefix = RootPrefix(p, windows);
        p = p[prefix.Length..];

        var rooted = p.StartsWith('/') || prefix.StartsWith("//", StringComparison.Ordinal);
        var stack = new List<string>();
        foreach (var seg in p.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (seg == ".")
                continue;
            if (seg == "..")
            {
                if (stack.Count > 0 && stack[^1] != "..")
                    stack.RemoveAt(stack.Count - 1);
                else if (!rooted)
                    stack.Add("..");
            }
            else
            {
                stack.Add(seg);
            }
        }

        return prefix + (rooted ? "/" : "") + string.Join('/', stack);
    }

    private static string RootPrefix(string p, bool windows)
    {
        if (IsDrive(p))
            return p[..2];
        if (!windows || p.Length < 3 || !p.StartsWith("//", StringComparison.Ordinal) || p[2] == '/')
            return "";

        var isDevice = p.Length >= 4 && (p[2] is '?' or '.') && p[3] == '/';
        if (!isDevice)
            return p[..(2 + ServerShareLength(p[2..]))];

        if (IsDrive(p[4..]))
            return p[..6];
        if (p[4..].StartsWith("UNC/", StringComparison.OrdinalIgnoreCase) && ServerShareLength(p[8..]) > 0)
            return p[..(8 + ServerShareLength(p[8..]))];
        return p[..3];
    }

    private static bool IsDrive(string p) => p.Length >= 2 && char.IsLetter(p[0]) && p[1] == ':';

    private static int ServerShareLength(string s)
    {
        if (s.Length == 0 || s[0] == '/')
            return 0;
        var server = s.IndexOf('/');
        var share = server < 0 ? -1 : s.IndexOf('/', server + 1);
        return share < 0 ? s.Length : share;
    }

    /// <summary>
    /// Returns null if the directory is not inside a worktree.
    /// </summary>
    public static string? GetMainProjectRoot(string cwd)
    {
        var normalized = cwd.Replace('\\', '/');
        const string marker = "dydo/_system/.local/worktrees/";
        var markerIndex = normalized.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (markerIndex < 0)
            return null;
        return normalized[..markerIndex].TrimEnd('/');
    }

    public static string? ResolveCommandRoot(string? root)
    {
        if (root == null)
            return Environment.CurrentDirectory;

        string? start = null;
        if (File.Exists(root))
            start = Path.GetDirectoryName(Path.GetFullPath(root));
        else if (Directory.Exists(root))
            start = Path.GetFullPath(root);

        var projectRoot = start == null ? null : FindProjectRoot(start);
        if (projectRoot == null)
        {
            ConsoleOutput.WriteError($"No dydo project found at {root}");
            return null;
        }

        Console.WriteLine($"Root: {projectRoot}");
        return projectRoot;
    }

    public static string NormalizeForPattern(string path)
    {
        var normalized = path.Replace('\\', '/');

        if (normalized.StartsWith("./"))
            normalized = normalized[2..];

        return normalized.TrimStart('/');
    }

    public static string NormalizeForKey(string path)
    {
        return NormalizeForPattern(path).ToLowerInvariant();
    }

    /// <summary>
    /// Ensures the dydo/_system/.local/ directory exists. Needed in worktrees where
    /// the gitignored .local/ directory is absent.
    /// </summary>
    public static void EnsureLocalDirExists(string dydoRoot)
    {
        var localDir = Path.Combine(dydoRoot, "_system", ".local");
        Directory.CreateDirectory(localDir);
    }

    [GeneratedRegex(@"^[a-z0-9]+([.\-][a-z0-9]+)*$")]
    private static partial Regex KebabCaseRegex();

    [GeneratedRegex(@"^(con|prn|aux|nul|com[1-9]|lpt[1-9])\.")]
    private static partial Regex WindowsDeviceRegex();

    [GeneratedRegex(@"([a-z])([A-Z])")]
    private static partial Regex PascalCaseRegex();

    [GeneratedRegex(@"-+")]
    private static partial Regex MultipleHyphensRegex();
}
