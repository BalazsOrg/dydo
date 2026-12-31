namespace DynaDocs.Tests.Integration.Archive;

using System.Text;
using DynaDocs.Services;

internal static class TreeState
{
    public static string Of(string tree)
    {
        var text = new StringBuilder();
        foreach (var entry in Entries(new DirectoryInfo(tree)).OrderBy(e => Relative(tree, e), StringComparer.Ordinal))
        {
            var mode = OperatingSystem.IsWindows() ? "" : Convert.ToString((int)entry.UnixFileMode, 8);
            text.Append(Relative(tree, entry)).Append(' ').Append(mode).Append(' ').Append(Body(entry)).Append('\n');
        }
        foreach (var args in new[]
        {
            new[] { "rev-parse", "HEAD" }, ["symbolic-ref", "-q", "HEAD"],
            ["status", "--porcelain=v1", "--ignored", "--untracked-files=all"],
            ["diff", "--cached", "--binary"], ["diff", "--binary"],
        })
        {
            var result = GitRunner.Run(tree, args);
            var detached = args[0] == "symbolic-ref" && result.ExitCode == 1 && result.Error.Length == 0 && result.Output.Length == 0;
            if (!result.Ok && !detached)
                throw new InvalidOperationException($"git {string.Join(' ', args)} failed in {tree} (exit {result.ExitCode}): {result.Error}");
            text.Append("== git ").Append(string.Join(' ', args)).Append('\n').Append(result.Text);
        }
        return text.ToString();
    }

    internal static IEnumerable<FileSystemInfo> Entries(DirectoryInfo folder, bool root = true)
    {
        foreach (var entry in folder.EnumerateFileSystemInfos())
        {
            if (root && entry.Name == ".git")
                continue;
            yield return entry;
            if (entry is DirectoryInfo { LinkTarget: null } directory)
                foreach (var child in Entries(directory, root: false))
                    yield return child;
        }
    }

    private static string Body(FileSystemInfo entry)
    {
        if (entry.LinkTarget != null)
            return "link " + entry.LinkTarget;
        if (entry is DirectoryInfo)
            return "folder";
        if (OperatingSystem.IsWindows())
            return "file " + Convert.ToBase64String(File.ReadAllBytes(entry.FullName));
        var (type, links) = NativeFiles.Stat(entry.FullName);
        return type == 0x8000
            ? $"file links={links} " + Convert.ToBase64String(File.ReadAllBytes(entry.FullName))
            : $"special type={Convert.ToString(type, 8)}";
    }

    private static string Relative(string tree, FileSystemInfo entry) => Path.GetRelativePath(tree, entry.FullName).Replace('\\', '/');
}
