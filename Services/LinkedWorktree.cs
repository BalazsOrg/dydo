namespace DynaDocs.Services;

using DynaDocs.Utils;

/// <summary>
/// A linked worktree as it is now. A path read earlier proves nothing: the worktree can have been moved and a clone or
/// another worktree put in its place (DYD-4847), or locked since (DYD-4848). So whatever removes one asks
/// <see cref="Prove"/> right before, and removes what that proved. <see cref="Mark"/> tells the worktree a run began with
/// from one added later under the same name.
/// </summary>
internal static class LinkedWorktree
{
    /// <summary>
    /// Git's own folder for the worktree registered at <paramref name="path"/>, once it is certain that the folder there, if
    /// any, is that worktree, that it is not locked and that no other worktree goes with it; otherwise why not.
    /// </summary>
    /// <param name="path">Where the worktree is registered.</param>
    /// <param name="common">The repository's common git directory.</param>
    /// <param name="askGit">
    /// Whether git has to agree. False only for the last look before a removal: that one reads files alone and starts no
    /// process, so a writer gets no more time after the contents were compared (DYD-4869).
    /// </param>
    public static (string Record, string? Refusal) Prove(string path, string common, bool askGit = true)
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
            if (askGit && !GitAgrees(path, here[0], common))
                return (here[0], "git reads another folder or repository there (core.worktree or commondir), so what it holds is unknown");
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
        var own = PathContainment.Real(text[pointer.Length..].TrimEnd('\r', '\n'), path);
        if (!PathContainment.Same(Path.GetDirectoryName(own) ?? own, Path.Combine(common, "worktrees")))
            return "the folder at its path is not this repository's worktree";
        return records is [var record] && PathContainment.Same(record, own) ? null : "another worktree of this repository is at its path";
    }

    // Settings and a commondir file can point git elsewhere, and then it lists none of what is in this folder.
    private static bool GitAgrees(string path, string record, string common)
    {
        var folder = Directory.Exists(path);
        string Ask(params string[] what) => SafeDeleteGit.Require(folder ? path : record, ["rev-parse", .. what]);
        return PathContainment.Same(Ask("--path-format=absolute", "--git-common-dir"), common)
            && (!folder || Ask("--is-inside-work-tree") == "true" && Ask("--show-cdup").Length == 0);
    }

    // Of the path itself, not of what a link there names; null when nothing is there.
    private static FileAttributes? Attributes(string path) =>
        new FileInfo(LinkSafeDelete.Extended(path)).Attributes is var attributes && (int)attributes == -1 ? null : attributes;

    /// <summary>The folders git keeps for its linked worktrees.</summary>
    public static string[] Records(string common) =>
        Path.Combine(common, "worktrees") is var records && Directory.Exists(records) ? Directory.GetDirectories(records) : [];

    /// <summary>The same folders, each with the real path of the worktree it is for; throws, naming it, when one cannot be read.</summary>
    public static IEnumerable<(string Record, string Folder)> Registered(string common)
    {
        foreach (var record in Records(common))
            if (FolderOf(record) is { } folder)
                yield return (record, folder);
    }

    private static string? FolderOf(string record)
    {
        try
        {
            var pointer = Path.Combine(record, "gitdir");
            var text = File.Exists(pointer) ? File.ReadAllText(pointer).TrimEnd('\r', '\n') : "";
            // The .git file itself may be gone, or a link by now, so only its folder is resolved.
            return text.Length == 0 ? null : PathContainment.Real(Path.GetDirectoryName(text) ?? throw new InvalidDataException("it names no worktree"), record);
        }
        catch (Exception ex) when (ArchiveFailure.Expected(ex))
        {
            throw new InvalidDataException($"git's record {record} cannot be read ({ex.Message}); repair it, or remove it when its worktree is gone", ex);
        }
    }

    /// <summary>
    /// Puts an empty file into git's record of a worktree. One that is removed and added again gets a new record, often of the
    /// same name, and that does not have it. Git takes the file away with the record; otherwise the caller does.
    /// </summary>
    public static string Mark(string record)
    {
        var mark = Path.Combine(record, "dydo-" + Guid.NewGuid().ToString("N"));
        File.WriteAllBytes(mark, []);
        return mark;
    }

    /// <summary>Takes a <see cref="Mark"/> away again, if there is one. One that stays harms nothing: git does not read it.</summary>
    public static void Unmark(string? mark)
    {
        try
        {
            if (File.Exists(mark))
                File.Delete(mark);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // It goes with the worktree.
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
