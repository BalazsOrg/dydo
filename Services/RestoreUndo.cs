namespace DynaDocs.Services;

/// <summary>
/// What one restore has created so far, so a restore that is refused part-way can take it back. Only things this run
/// made are ever undone: a ref while it still points where this run put it, a worktree this run added, and the
/// empty parent folders it needed.
/// </summary>
internal sealed class RestoreUndo
{
    private const string Worktree = "worktree ";

    private readonly Stack<(string What, Func<bool> Undo)> _created = [];
    private readonly string _directory;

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
    }

    public void CreateRef(string name, string oid)
    {
        SafeDeleteGit.Require(_directory, "update-ref", name, oid, new string('0', oid.Length));
        _created.Push((name, () => SafeDeleteGit.Read(_directory, "update-ref", "--no-deref", "-d", name, oid).Ok));
    }

    /// <summary>Adds an empty worktree at <paramref name="path"/>, on the branch or detached at the commit <paramref name="start"/> names.</summary>
    public void AddWorktree(string path, string start)
    {
        var missing = new Stack<string>();
        for (var parent = Path.GetDirectoryName(path); parent != null && !Directory.Exists(parent); parent = Path.GetDirectoryName(parent))
            missing.Push(parent);
        // Outermost first, so undoing starts at the innermost.
        foreach (var folder in missing)
            _created.Push((folder, () => RemoveEmpty(folder)));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        SafeDeleteGit.Require(_directory, "worktree", "add", "--no-checkout", "--", path, start);
        _created.Push((Worktree + path, () => RemoveWorktree(path)));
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
                    break;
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

    // One locked or replaced since this run added it is somebody else's now.
    private bool RemoveWorktree(string path) =>
        LinkedWorktree.Prove(path, new SafeDeleteRepository(_directory).Common) is (var record, null)
        && LinkedWorktree.Remove(_directory, path, record) == null;
}
