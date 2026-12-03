namespace DynaDocs.Utils;

/// <summary>
/// Whether one filesystem path is, or lies inside, another. Paths compare the way the
/// filesystem dydo supports there does: case-insensitively on Windows, case-sensitively
/// elsewhere, so on Linux <c>docs/guides</c> and <c>docs/Guides</c> are two places.
/// </summary>
internal static class PathContainment
{
    internal static StringComparison Comparison =>
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    internal static bool Same(string a, string b) =>
        string.Equals(Full(a), Full(b), Comparison);

    internal static bool Within(string path, string root)
    {
        // A volume root such as "/" or "C:\" already ends in its separator; never double it.
        var parent = Path.GetFullPath(root);
        if (!Path.EndsInDirectorySeparator(parent)) parent += Path.DirectorySeparatorChar;
        return Same(path, root) || Path.GetFullPath(path).StartsWith(parent, Comparison);
    }

    private static string Full(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
}
