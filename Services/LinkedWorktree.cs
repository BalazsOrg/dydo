namespace DynaDocs.Services;

using DynaDocs.Utils;

/// <summary>
/// A linked worktree as it is now. A path read earlier proves nothing: the worktree can have been moved and a clone or
/// another worktree put in its place (DYD-4847), or locked since (DYD-4848). So whatever removes one asks
/// <see cref="Prove"/> right before, and removes what that proved. The proof reads git's own files and starts no process,
/// so it can stand between the last look at the contents and the removal without giving a writer more time (DYD-4869).
/// </summary>
internal static class LinkedWorktree
{
    /// <summary>
    /// Git's own folder for the worktree registered at <paramref name="path"/>, once it is certain that the folder there, if
    /// any, is that worktree, that it is not locked and that no other worktree goes with it; otherwise why not.
    /// </summary>
    public static (string Record, string? Refusal) Prove(string path, string common)
    {
        try
        {
            var real = PathContainment.Real(path);
            var registered = Registered(common).ToList();
            var here = registered.Where(tree => PathContainment.Same(tree.Folder, real)).Select(tree => tree.Record).ToList();
            if (Taken(path, common, here) is { } taken)
                return ("", taken + "; if you moved the worktree, run git worktree repair <its new path>");
            if (here.Count == 0)
                return ("", "git has no worktree registered at its path any more");
            if (File.Exists(Path.Combine(here[0], "locked")))
                return (here[0], "it is locked");
            var inside = PathContainment.Within(common, real) ? $"the repository's git folder, {common}"
                : registered.Where(tree => !PathContainment.Same(tree.Folder, real) && PathContainment.Within(tree.Folder, real) && Directory.Exists(tree.Folder))
                    .Select(tree => $"another worktree, {tree.Folder}").FirstOrDefault();
            return (here[0], inside == null ? null : $"it contains {inside}; remove or move that first");
        }
        catch (Exception ex) when (ArchiveFailure.Expected(ex))
        {
            return ("", $"whether it is this repository's worktree cannot be told: {ex.Message}");
        }
    }

    // What is at the path in the worktree's place, or null. A worktree and git's record of it name each other.
    private static string? Taken(string path, string common, List<string> records)
    {
        var there = Attributes(path);
        if (there == null)
            return records.Count > 1 ? "git has more than one worktree registered at its path" : null;
        if (there.Value.HasFlag(FileAttributes.ReparsePoint) || !there.Value.HasFlag(FileAttributes.Directory))
            return "a link or a file is at its path, not its folder";
        const string pointer = "gitdir: ";
        var file = Path.Combine(path, ".git");
        var text = Attributes(file) is { } kind && !kind.HasFlag(FileAttributes.ReparsePoint) && !kind.HasFlag(FileAttributes.Directory) ? File.ReadAllText(file) : "";
        if (!text.StartsWith(pointer, StringComparison.Ordinal))
            return "the folder at its path is not this repository's worktree";
        var own = PathContainment.Real(Path.GetFullPath(text[pointer.Length..].TrimEnd('\r', '\n'), path));
        if (!PathContainment.Same(Path.GetDirectoryName(own)!, Path.Combine(common, "worktrees")))
            return "the folder at its path is not this repository's worktree";
        return records is [var record] && PathContainment.Same(record, own) ? null : "another worktree of this repository is at its path";
    }

    // Of the path itself, not of what a link there names; null when nothing is there.
    private static FileAttributes? Attributes(string path) =>
        new FileInfo(LinkSafeDelete.Extended(path)).Attributes is var attributes && (int)attributes == -1 ? null : attributes;

    /// <summary>The folders git keeps for its linked worktrees, each with the real path of the worktree it is for.</summary>
    public static IEnumerable<(string Record, string Folder)> Registered(string common)
    {
        var records = Path.Combine(common, "worktrees");
        foreach (var record in Directory.Exists(records) ? Directory.EnumerateDirectories(records) : [])
        {
            var pointer = Path.Combine(record, "gitdir");
            if (File.Exists(pointer))
                yield return (record, PathContainment.Real(Path.GetDirectoryName(Path.GetFullPath(File.ReadAllText(pointer).TrimEnd('\r', '\n'), record))!));
        }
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
            var folder = Directory.Exists(path);
            var identity = folder && OperatingSystem.IsWindows() ? SafeDeleteWindowsMetadata.Identity(path) : null;
            // Only on Windows can a recursive delete follow a link out. Elsewhere the links stay, in case git refuses.
            if (folder && OperatingSystem.IsWindows())
                LinkSafeDelete.UnlinkAll(path);
            else if (folder)
                LinkSafeDelete.OpenFolders(path);
            var removal = SafeDeleteGit.Read(repository, "worktree", "remove", "--force", "--", path);
            // 128 is git refusing before it touches anything.
            if (removal.ExitCode == 128 || Directory.Exists(record))
                return $"git did not remove it: {removal.ErrorLine}";
            // After a success, whatever is at the path is new.
            if (removal.Ok || !Directory.Exists(path))
                return null;
            // Git for Windows drops the registration and then stops at a path past 260 characters. Nowhere else can dydo delete what git could not.
            if (identity == null || SafeDeleteWindowsMetadata.Identity(path) != identity)
                return partly + removal.ErrorLine;
            LinkSafeDelete.DeleteTree(path);
            return Directory.Exists(path) ? partly + "its folder is still there" : null;
        }
        catch (Exception ex) when (ArchiveFailure.Expected(ex))
        {
            return partly + ex.Message;
        }
    }

    /// <summary>
    /// Deletes <paramref name="branch"/> while it points at <paramref name="tip"/> and no worktree has it checked out, or says why it stays.
    /// Git cannot check both at once, so a checkout that came in between gets its branch back.
    /// </summary>
    public static string? DeleteBranch(string repository, string branch, string tip)
    {
        const string held = "another worktree has it checked out";
        var name = "refs/heads/" + branch;
        bool CheckedOut() => new SafeDeleteRepository(repository).Trees.Any(tree => string.Equals(tree.Branch, branch, PathContainment.Comparison));
        if (CheckedOut())
            return held;
        if (!SafeDeleteGit.Read(repository, "update-ref", "--no-deref", "-d", name, tip).Ok)
            return "it moved after it was judged, or git could not delete it";
        if (!CheckedOut())
            return null;
        return SafeDeleteGit.Read(repository, "update-ref", name, tip, new string('0', tip.Length)).Ok || SafeDeleteGit.Ref(repository, name) != null
            ? held : $"{held}, but it was just deleted and could not be put back; run git update-ref {name} {tip}";
    }
}
