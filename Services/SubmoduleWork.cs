namespace DynaDocs.Services;

/// <summary>
/// Work inside a worktree's initialized submodules that removing the tree would lose. The archive reads
/// only the superproject, and a linked worktree keeps its submodules' git directories inside its own
/// admin folder, so <c>dydo archive clean</c> keeps any tree with a submodule that has staged, unstaged or
/// untracked changes, or a commit on any local ref (HEAD, a branch, a tag, the stash) that none of that
/// submodule's remote refs reach. Clean, pushed submodules go with the tree. A remote-tracking ref can be out of date,
/// so a real run also asks the remotes; one that cannot be asked keeps the tree. A dry run goes by the refs.
/// </summary>
internal static class SubmoduleWork
{
    /// <summary>Why the tree must be kept, naming the submodule, or null when there is nothing to lose.</summary>
    public static string? Find(string worktree, bool askRemotes)
    {
        var status = GitRunner.Run(worktree, "submodule", "status", "--recursive");
        if (!status.Ok)
            return $"git could not check its submodules ({status.Error}); check them yourself, then remove it";
        foreach (var path in InitializedPaths(status.Text))
        {
            var problem = Problem(Path.Combine(worktree, path), askRemotes);
            if (problem != null)
                return $"submodule {path} {problem}; commit and push it, or clean it, first";
        }

        return null;
    }

    /// <summary>What a repository inside the worktree holds that its own remotes lack, or null.</summary>
    public static string? Problem(string submodule, bool askRemotes)
    {
        var bare = GitRunner.Run(submodule, "rev-parse", "--is-bare-repository").Text.Trim() == "true";
        var changes = bare ? null : GitRunner.Run(submodule, "status", "--porcelain", "--untracked-files=normal", "--ignore-submodules=none");
        if (changes is { Ok: false })
            return $"could not be checked ({changes.Error})";
        if (changes?.Text.Length > 0)
            return "has uncommitted or untracked changes";
        var unpushed = GitRunner.Run(submodule, "rev-list", "-n", "1", "HEAD", "--all", "--not", "--remotes");
        if (!unpushed.Ok)
            return $"could not be checked ({unpushed.Error})";
        if (unpushed.Text.Trim().Length > 0)
            return "has commits on no remote ref";
        return askRemotes ? NoLongerHeld(submodule) : null;
    }

    // Nothing of the repository's own changes: fetching the ordinary way would drop or move the very refs in question.
    private static string? NoLongerHeld(string repository)
    {
        var tips = Lines(repository, "for-each-ref", "--format=%(objectname)", "refs/heads", "refs/tags", "refs/stash")
            .Append(SafeDeleteGit.Require(repository, "rev-parse", "HEAD")).ToHashSet();
        var remotes = Lines(repository, "remote");
        var advertised = new HashSet<string>();
        foreach (var remote in remotes)
        {
            var refs = GitRunner.Run(repository, "ls-remote", "--", remote);
            if (!refs.Ok)
                return $"could not be compared with its remote {remote} ({refs.Error})";
            advertised.UnionWith(refs.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split('\t')[0]));
        }

        tips.ExceptWith(advertised);
        if (tips.Count == 0)
            return null;
        // The remote may only have moved on from these commits, which takes its new history to tell.
        var space = "refs/dydo-fetch/" + Guid.NewGuid().ToString("N");
        try
        {
            for (var i = 0; i < remotes.Length; i++)
                if (GitRunner.Run(repository, "-c", "gc.auto=0", "-c", "maintenance.auto=false", "fetch", "--quiet", "--refmap=", "--no-tags",
                        "--no-write-fetch-head", "--no-recurse-submodules", "--", remotes[i], $"+refs/heads/*:{space}/{i}/*") is { Ok: false } failed)
                    return $"could not be compared with its remote {remotes[i]} ({failed.Error})";
            return Lines(repository, ["rev-list", "-n", "1", .. tips, "--not", $"--glob={space}/*"]).Length > 0 ? "has commits its remotes no longer hold" : null;
        }
        finally
        {
            foreach (var name in Lines(repository, "for-each-ref", "--format=%(refname)", space))
                SafeDeleteGit.Read(repository, "update-ref", "--no-deref", "-d", name);
        }
    }

    private static string[] Lines(string directory, params string[] args) =>
        SafeDeleteGit.Require(directory, args).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    // git submodule status prints "<state><sha> <path>[ (<describe>)]"; state '-' is not initialized.
    private static IEnumerable<string> InitializedPaths(string status)
    {
        foreach (var line in status.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (line.StartsWith('-'))
                continue;
            var afterSha = line.IndexOf(' ');
            if (afterSha < 0)
                continue;
            var path = line[(afterSha + 1)..];
            var describe = path.LastIndexOf(" (", StringComparison.Ordinal);
            yield return describe > 0 && path.EndsWith(')') ? path[..describe] : path;
        }
    }
}
