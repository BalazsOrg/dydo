namespace DynaDocs.Services;

/// <summary>
/// What one restore has created so far, so a restore that is refused part-way can take it back. Only things this run
/// made are ever undone: a ref while it still points where this run put it, a worktree this run added while it holds
/// nothing but what this run wrote, and the empty parent folders it needed.
/// </summary>
internal sealed class RestoreUndo
{
    private const string Worktree = "worktree ";

    private readonly Stack<(string What, Func<bool> Undo)> _created = [];
    private readonly string _directory;
    private string? _mark;

    private RestoreUndo(string directory) => _directory = directory;

    /// <summary>Runs <paramref name="restore"/>; when it throws, undoes what it created, names anything it could not undo, and rethrows.</summary>
    public static void Guard(string directory, TextWriter output, Action<RestoreUndo> restore)
    {
        var undo = new RestoreUndo(directory);
        try
        {
            restore(undo);
        }
        catch
        {
            undo.Rollback(output);
            throw;
        }
        finally
        {
            LinkedWorktree.Unmark(undo._mark);
        }
    }

    public void CreateRef(string name, string oid)
    {
        SafeDeleteGit.Require(_directory, "update-ref", name, oid, new string('0', oid.Length));
        const string heads = "refs/heads/";
        _created.Push((name, () => name.StartsWith(heads, StringComparison.Ordinal)
            ? LinkedWorktree.DeleteBranch(_directory, name[heads.Length..], oid) == null
            : SafeDeleteGit.Read(_directory, "update-ref", "--no-deref", "-d", name, oid).Ok));
    }

    /// <summary>
    /// Adds an empty worktree at <paramref name="path"/>, on the branch or detached at the commit <paramref name="start"/> names.
    /// <paramref name="archived"/> tells of a path in it which file of the entry the restore copies there, or what link it makes.
    /// </summary>
    public void AddWorktree(string path, string start, Func<string, (string? Copy, string? Link)> archived)
    {
        var missing = new Stack<string>();
        for (var parent = Path.GetDirectoryName(path); parent != null && !Directory.Exists(parent); parent = Path.GetDirectoryName(parent))
            missing.Push(parent);
        // Outermost first, so undoing starts at the innermost.
        foreach (var folder in missing)
            _created.Push((folder, () => RemoveEmpty(folder)));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var common = new SafeDeleteRepository(_directory).Common;
        var before = LinkedWorktree.Records(common);
        SafeDeleteGit.Require(_directory, "worktree", "add", "--no-checkout", "--", path, start);
        _created.Push((Worktree + path, () => RemoveWorktree(path, common, start, archived)));
        if (LinkedWorktree.Records(common).Except(before).ToArray() is [var record])
            _mark = LinkedWorktree.Mark(record);
    }

    private void Rollback(TextWriter output)
    {
        var left = new List<string>();
        while (_created.TryPop(out var step))
            if (!Undone(step.Undo))
            {
                left.Add(step.What);
                // A worktree that stays needs what was created before it: its branch and its folder.
                if (step.What.StartsWith(Worktree, StringComparison.Ordinal))
                {
                    left.AddRange(_created.Select(earlier => earlier.What));
                    break;
                }
            }
        output.WriteLine(left.Count == 0
            ? "Restore refused: everything it had created was removed again, and the archive is unchanged"
            : $"Restore refused; the archive is unchanged, but these could not be removed again: {string.Join(", ", left)}");
    }

    private static bool Undone(Func<bool> undo)
    {
        try
        {
            return undo();
        }
        catch (Exception ex) when (ArchiveFailure.Expected(ex))
        {
            return false;
        }
    }

    private static bool RemoveEmpty(string folder)
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder);
        return true;
    }

    // One locked, replaced, switched to another branch or given a file since this run added it is somebody else's now.
    private bool RemoveWorktree(string path, string common, string start, Func<string, (string? Copy, string? Link)> archived)
    {
        bool StillIts(bool askGit) => _mark != null && LinkedWorktree.Prove(path, common, askGit) is (var record, null) && record == Path.GetDirectoryName(_mark) && File.Exists(_mark);
        if (!StillIts(askGit: true))
            return false;
        var branch = SafeDeleteGit.Read(path, "symbolic-ref", "-q", "HEAD").Text.Trim();
        // Comparing the files can take a while, so which worktree it is gets asked again after that.
        return (branch.Length > 0 ? branch == "refs/heads/" + start : SafeDeleteGit.Require(path, "rev-parse", "--verify", "HEAD") == start)
            && HoldsOnlyTheRestored(path, archived) && StillIts(askGit: false) && LinkedWorktree.Remove(_directory, path, Path.GetDirectoryName(_mark)!) == null;
    }

    // Git tells what is not as the index has it. The restore wrote that from the entry, perhaps not to the end; anything else is somebody's.
    private static bool HoldsOnlyTheRestored(string path, Func<string, (string? Copy, string? Link)> archived)
    {
        string[] Listed(string which) => SafeDeleteGit.Read(path, "ls-files", which, "-z") is { Ok: true } files ? files.Entries
            : throw new InvalidDataException("git could not list the restored files");
        bool Restored(string file)
        {
            var info = new FileInfo(LinkSafeDelete.Extended(Path.Combine(path, file)));
            if ((int)info.Attributes == -1)
                return false;
            if (LinkSafeDelete.IsLink(info))
                return info.LinkTarget == archived(file).Link;
            return !info.Attributes.HasFlag(FileAttributes.Directory) && archived(file).Copy is { } copy && IsStartOf(info, copy);
        }

        return Listed("--others").All(Restored)
            && Listed("--modified").All(file => (int)new FileInfo(LinkSafeDelete.Extended(Path.Combine(path, file))).Attributes == -1 || Restored(file));
    }

    private static bool IsStartOf(FileInfo file, string copy)
    {
        using var written = file.OpenRead();
        using var whole = File.OpenRead(copy);
        var (some, same) = (new byte[81920], new byte[81920]);
        for (int read; (read = written.ReadAtLeast(some, some.Length, throwOnEndOfStream: false)) > 0;)
            if (whole.ReadAtLeast(same.AsSpan(0, read), read, throwOnEndOfStream: false) != read || !some.AsSpan(0, read).SequenceEqual(same.AsSpan(0, read)))
                return false;
        return true;
    }
}
