namespace DynaDocs.Utils;

public static partial class PathUtils
{
    public static string? FindProjectRoot(string? startPath = null)
    {
        return ConfigFileLocator.FindProjectRoot(startPath);
    }

    internal static string DocumentPath(string path) => path.Replace(Path.DirectorySeparatorChar, '/');

    public static string ResolvePath(string sourcePath, string relativePath)
    {
        var sourceDir = Path.GetDirectoryName(sourcePath) ?? "";
        var resolved = Path.GetFullPath(Path.Combine(sourceDir, relativePath));
        return DocumentPath(resolved);
    }

    public static string GetRelativePath(string fromPath, string toPath)
    {
        var fromDir = Path.GetDirectoryName(fromPath);
        var link = DocumentPath(Path.GetRelativePath(string.IsNullOrEmpty(fromDir) ? "." : fromDir, toPath));
        return link.StartsWith("../", StringComparison.Ordinal) ? link : "./" + link;
    }
}
