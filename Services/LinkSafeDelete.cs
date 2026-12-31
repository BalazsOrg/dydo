namespace DynaDocs.Services;

internal static class LinkSafeDelete
{
    public static bool IsLink(FileSystemInfo entry) => entry.Attributes.HasFlag(FileAttributes.ReparsePoint);

    public static void UnlinkAll(string root)
    {
        Open(root);
        foreach (var entry in new DirectoryInfo(Extended(root)).EnumerateFileSystemInfos())
        {
            if (IsLink(entry))
                RemoveLink(entry);
            else if (entry is DirectoryInfo directory)
                UnlinkAll(directory.FullName);
        }
    }

    public static void DeleteTree(string root)
    {
        var top = new DirectoryInfo(Extended(root));
        if (!top.Exists)
            return;
        if (IsLink(top))
        {
            RemoveLink(top);
            return;
        }

        DeleteContents(top);
        top.Attributes = FileAttributes.Directory;
        top.Delete();
    }

    public static void OpenFolders(string root)
    {
        if (OperatingSystem.IsWindows())
            return;
        Open(root);
        foreach (var folder in new DirectoryInfo(root).EnumerateDirectories().Where(folder => !IsLink(folder)))
            OpenFolders(folder.FullName);
    }

    private static void Open(string folder)
    {
        const UnixFileMode owner = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
        if (OperatingSystem.IsWindows() || File.GetUnixFileMode(folder) is var mode && (mode & owner) == owner)
            return;
        File.SetUnixFileMode(folder, mode | owner);
    }

    private static void DeleteContents(DirectoryInfo directory)
    {
        Open(directory.FullName);
        foreach (var entry in directory.EnumerateFileSystemInfos())
        {
            if (IsLink(entry))
            {
                RemoveLink(entry);
                continue;
            }

            if (entry is DirectoryInfo child)
                DeleteContents(child);
            entry.Attributes = entry is DirectoryInfo ? FileAttributes.Directory : FileAttributes.Normal;
            entry.Delete();
        }
    }

    private static void RemoveLink(FileSystemInfo link)
    {
        if (OperatingSystem.IsWindows() && link is DirectoryInfo directory)
            directory.Delete(recursive: false);
        else
            File.Delete(link.FullName);
    }

    internal static string Extended(string path)
    {
        var full = Path.GetFullPath(path);
        if (!OperatingSystem.IsWindows() || full.StartsWith(@"\\?\", StringComparison.Ordinal))
            return full;
        return full.StartsWith(@"\\", StringComparison.Ordinal) ? @"\\?\UNC\" + full[2..] : @"\\?\" + full;
    }
}
