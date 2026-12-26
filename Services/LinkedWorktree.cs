namespace DynaDocs.Services;

using DynaDocs.Utils;

/// <summary>
/// A linked worktree as it is now. A path read earlier proves nothing: the worktree can have been moved and a clone or
/// another worktree put in its place (DYD-4847), or locked since (DYD-4848). So whatever removes one asks
/// <see cref="Prove"/> right before, and removes what that proved.
/// </summary>
internal static class LinkedWorktree
{
    /// <summary>
    /// Git's own folder for the worktree registered at <paramref name="path"/>, once it is certain that the folder there, if
    /// any, is that worktree and that it is not locked; otherwise why not. Changes nothing.
    /// </summary>
    public static (string Record, string? Refusal) Prove(string path, string common)
    {
        const string moved = "; if you moved the worktree, run git worktree repair <its new path>";
        string[] names = [path];
        string? own = null;
        var there = new FileInfo(LinkSafeDelete.Extended(path));
        // A missing path reports every attribute bit (-1).
        if ((int)there.Attributes != -1)
        {
            if (LinkSafeDelete.IsLink(there) || !there.Attributes.HasFlag(FileAttributes.Directory))
                return ("", "a link or a file is at its path, not its folder" + moved);
            string Ask(string what) => SafeDeleteGit.Read(path, "rev-parse", "--path-format=absolute", what).Text.TrimEnd('\r', '\n');
            var top = Ask("--show-toplevel");
            // Inside a repository but below its top, --show-cdup names the way up.
            if (top.Length == 0 || Ask("--show-cdup").Length > 0 || !PathContainment.Same(Ask("--git-common-dir"), common))
                return ("", "the folder at its path is not this repository's worktree" + moved);
            own = Ask("--git-dir");
            // Git answers with the real path, which differs when a folder further up is a link.
            names = [path, top];
        }

        var records = Records(names, common).ToList();
        if (records.Count == 0)
            return ("", "git has no worktree registered at its path any more");
        if (records.Count > 1 || own != null && !PathContainment.Same(records[0], own))
            return ("", "another worktree of this repository is at its path" + moved);
        return (records[0], File.Exists(Path.Combine(records[0], "locked")) ? "it is locked" : null);
    }

    /// <summary>The folders git keeps for the linked worktrees registered at any of <paramref name="paths"/>, found without the worktrees' own folders.</summary>
    public static IEnumerable<string> Records(string[] paths, string common)
    {
        var records = Path.Combine(common, "worktrees");
        return (Directory.Exists(records) ? Directory.EnumerateDirectories(records) : []).Where(record =>
        {
            var pointer = Path.Combine(record, "gitdir");
            return File.Exists(pointer) && Path.GetFullPath(File.ReadAllText(pointer).Trim(), record) is var registered
                && paths.Any(path => PathContainment.Same(registered, Path.Combine(path, ".git")));
        });
    }

    /// <summary>
    /// Removes the worktree <see cref="Prove"/> found at <paramref name="path"/>, folder and registration, or says what stopped
    /// that. Git decides: when it refuses, everything stays.
    /// </summary>
    public static string? Remove(string repository, string path, string record)
    {
        const string partly = "it could not be removed completely: ";
        try
        {
            var gitFile = Path.Combine(path, ".git");
            var pointer = File.Exists(gitFile) ? File.ReadAllText(gitFile) : null;
            // Only on Windows can a recursive delete follow a link out. Elsewhere the links stay, in case Git refuses.
            if (pointer != null && OperatingSystem.IsWindows())
                LinkSafeDelete.UnlinkAll(path);
            else if (pointer != null)
                LinkSafeDelete.OpenFolders(path);
            var removal = SafeDeleteGit.Read(repository, "worktree", "remove", "--force", "--", path);
            // 128 is Git refusing before it touches anything.
            if (removal.ExitCode == 128 || Directory.Exists(record))
                return $"git did not remove it: {removal.ErrorLine}";
            // Git drops the registration even when it could not delete the whole folder, as with paths past 260 characters
            // on Windows. Only that rest is deleted here; after a success, anything at the path is new.
            if (removal.Ok || !Directory.Exists(path))
                return null;
            if (Path.Exists(gitFile) && !(File.Exists(gitFile) && File.ReadAllText(gitFile) == pointer))
                return partly + "something else is at its path now";
            LinkSafeDelete.DeleteTree(path);
            return Directory.Exists(path) ? partly + "its folder is still there" : null;
        }
        catch (Exception ex) when (ArchiveFailure.Expected(ex))
        {
            return partly + ex.Message;
        }
    }
}
