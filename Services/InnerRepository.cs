namespace DynaDocs.Services;

using DynaDocs.Utils;

/// <summary>
/// One Git repository that goes when a worktree does: a submodule, a clone, or (<paramref name="stored"/>) only the
/// git directory of a submodule that is no longer checked out. No archive holds its commits, so it says what its
/// remotes lack: a change that is not committed, or a commit named by a HEAD or any ref of its own other than the
/// copies it keeps of its remotes' refs. A copy can outlive what it copies, so a real run asks the remotes, which hold
/// what their branches and tags reach; a dry run goes by the copies. A remote inside one of the
/// <paramref name="going"/> folders goes too, so it holds nothing. A linked worktree of its own outside them would lose
/// its repository.
/// </summary>
internal sealed class InnerRepository(string folder, bool stored, IReadOnlyList<string> going)
{
    private const string Fetched = "refs/dydo-asked/";
    private static readonly string[] Copies = [Fetched, "refs/dydo-fetch/", "refs/remotes/", "refs/prefetch/"];

    // A stored one may name a checkout that is gone, which git would refuse to start from.
    private readonly string[] _at = stored ? ["--git-dir=.", "--work-tree=."] : [];

    /// <summary>What it holds that would be lost, or null; and what to do about it where that is not the usual.</summary>
    public (string? Problem, string? Advice) Work(bool askRemotes)
    {
        if (Uncommitted() is { Problem: not null } uncommitted)
            return uncommitted;
        var worktrees = Lines("worktree", "list", "--porcelain");
        if (LinkedOutside(worktrees) is { } linked)
            return ($"has a linked worktree outside this one, {linked}", "remove that one first, or, if its folder is gone, run git worktree prune in the repository");
        var remotes = SafeDeleteGit.Remotes(Git);
        var outside = remotes.Where(remote => !GoesToo(remote)).ToArray();
        if (askRemotes)
            DropFetched();
        var heads = Heads(worktrees);
        var unpushed = Git(["rev-list", "-n", "1", .. heads, .. Copies.Select(space => $"--exclude={space}*"), "--all",
            "--not", .. remotes.Except(outside).Select(remote => $"--exclude={remote}/*"), "--remotes"]);
        if (!unpushed.Ok)
            return ($"could not be checked ({unpushed.ErrorLine})", null);
        if (unpushed.Text.Trim().Length > 0)
            return ("has commits on no remote ref" + (outside.Length < remotes.Length ? ", not counting a remote inside this worktree" : ""), null);
        return askRemotes ? NoLongerHeld(heads, outside) : (null, null);
    }

    /// <summary>Its changes, checkouts and refs now. Two that are equal say that what was found in between still holds; asking the remotes can take minutes.</summary>
    public string State() => string.Join('\n', [Uncommitted().Problem ?? "", .. Lines("worktree", "list", "--porcelain"),
        .. Lines("for-each-ref", "--format=%(objectname) %(refname)").Where(line => !line.Contains(' ' + Fetched, StringComparison.Ordinal))]);

    /// <summary>The commits only its logs name, without the ones another of them reaches.</summary>
    public IReadOnlyList<string> OnlyLogged()
    {
        var lost = Lines(["rev-list", "--parents", "--ignore-missing", "--reflog", "--not", .. Heads(Lines("worktree", "list", "--porcelain")), "--all"]).Select(line => line.Split(' ')).ToList();
        var reached = lost.SelectMany(line => line.Skip(1)).ToHashSet();
        return [.. lost.Select(line => line[0]).Where(commit => !reached.Contains(commit))];
    }

    // QUIRK(Git): status says nothing of what a paused operation has put aside, nor of what a clean filter left out of a file.
    private (string? Problem, string? Advice) Uncommitted()
    {
        const string elsewhere = "is set to read another place (core.worktree, core.bare or commondir), so Git does not tell all that is in it";
        var asked = Git("rev-parse", "--absolute-git-dir");
        if (!asked.Ok)
            return ($"could not be checked ({asked.ErrorLine})", null);
        var own = asked.Text.TrimEnd('\r', '\n');
        if (ReadsAnothersRefs(own))
            return (elsewhere, null);
        if (LinkedWorktree.Records(own).Prepend(own).Select(SafeDeleteRepository.InProgress).FirstOrDefault(found => found != null) is { } operation)
            return ($"is in the middle of a Git operation ({operation}) that can hold changes", "finish or abort it first");
        if (File.Exists(Path.Combine(own, "locked")))
            return ("is a locked worktree of another repository", "unlock it there first");
        if (Changes(elsewhere) is { } changes)
            return (changes, null);
        return !stored && UnstoredBytes.In(folder, Git).FirstOrDefault() is { } file
            ? ($"has a part of {file} that is not committed, since a Git filter leaves it out", "copy that file out, then delete it and check it out again, first") : (null, null);
    }

    // A repository's refs are its own, or, for a linked worktree, those of the repository that keeps the worktree's record.
    private bool ReadsAnothersRefs(string own)
    {
        var common = Git("rev-parse", "--path-format=absolute", "--git-common-dir").Text.TrimEnd('\r', '\n');
        return common.Length > 0 && !PathContainment.Same(own, common) && !PathContainment.Same(Path.GetDirectoryName(own)!, Path.Combine(common, "worktrees"));
    }

    private string? Changes(string elsewhere)
    {
        if (stored)
            return !File.Exists(Path.Combine(folder, "index")) ? null : Git("diff", "--cached", "--quiet") switch
            {
                { ExitCode: 0 } => null,
                { ExitCode: 1 } => "has staged changes",
                var failed => $"could not be checked ({failed.ErrorLine})"
            };
        var own = Path.Combine(folder, ".git");
        if (Git("rev-parse", "--is-bare-repository").Text.Trim() == "true")
            // Beside the .git of a bare repository usually stand its worktrees, which are looked at by themselves.
            return Path.Exists(own) && Directory.EnumerateFileSystemEntries(folder).Any(entry => entry != own && !Path.Exists(Path.Combine(entry, ".git"))) ? elsewhere : null;
        var status = Git("status", "--porcelain", "--untracked-files=normal", "--ignore-submodules=none");
        if (!status.Ok)
            return $"could not be checked ({status.ErrorLine})";
        if (Git("rev-parse", "--is-inside-work-tree").Text.Trim() != "true" || Git("rev-parse", "--show-cdup").Text.Trim().Length > 0)
            return elsewhere;
        return status.Text.Length > 0 || HiddenEdits() ? "has uncommitted or untracked changes" : null;
    }

    // QUIRK(Git): status passes over a file marked assume-unchanged or skip-worktree, whatever was edited in it.
    private bool HiddenEdits()
    {
        if (!Git("ls-files", "-v", "-z").Entries.Any(entry => entry[0] == 'S' || char.IsLower(entry[0])))
            return false;
        using var snapshot = UncommittedSnapshot.Take(folder, "HEAD");
        return snapshot.Tracked.Count > 0;
    }

    // Its own HEAD and those of worktrees it has; all zeros is a branch with no commit yet.
    private string[] Heads(string[] worktrees) =>
        [.. worktrees.Where(line => line.StartsWith("HEAD ", StringComparison.Ordinal)).Select(line => line[5..])
            .Append(Git("rev-parse", "--verify", "--quiet", "HEAD").Text.Trim()).Where(head => head.Trim('0').Length > 0).Distinct()];

    // The first listed is the repository's own checkout. A linked worktree of a repository that stays loses nothing.
    private string? LinkedOutside(string[] worktrees)
    {
        var common = Git("rev-parse", "--path-format=absolute", "--git-common-dir").Text.Trim();
        return !Goes(common) ? null : worktrees.Where(line => line.StartsWith("worktree ", StringComparison.Ordinal)).Skip(1)
            .Select(line => line["worktree ".Length..]).FirstOrDefault(path => !Goes(path));
    }

    private bool Goes(string path) => going.Any(root => PathContainment.Within(path, root));

    private bool GoesToo(string remote)
    {
        var url = Git("remote", "get-url", remote).Text.Trim();
        if (url.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            url = url["file://".Length..];
        var colon = url.IndexOf(':');
        var drive = OperatingSystem.IsWindows() && colon == 1;
        // Git reads a colon before the first slash as another machine.
        if (url.Length == 0 || colon >= 0 && !drive && !url[..colon].Contains('/'))
            return false;
        var path = Path.GetFullPath(url, folder);
        var common = Directory.Exists(path) ? GitRunner.Run(path, "rev-parse", "--path-format=absolute", "--git-common-dir") : null;
        return Goes(common is { Ok: true } ? common.Text.Trim() : path);
    }

    // Nothing of the repository's own changes: fetching the ordinary way would drop or move the very refs in question.
    private (string? Problem, string? Advice) NoLongerHeld(string[] heads, string[] remotes)
    {
        var tips = Lines("for-each-ref", "--format=%(objectname) %(refname)").Select(line => line.Split(' ', 2))
            .Where(tip => !Copies.Any(space => tip[1].StartsWith(space, StringComparison.Ordinal))).Select(tip => tip[0]).Concat(heads).ToHashSet();
        foreach (var remote in remotes)
        {
            if (tips.Count == 0)
                break;
            var refs = RemoteGit.Ask(folder, isolated: false, [.. _at, "ls-remote", "--", remote]);
            if (!refs.Ok)
                return Unanswered(remote, refs);
            tips.ExceptWith(refs.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split('\t'))
                .Where(line => line[1].StartsWith("refs/heads/", StringComparison.Ordinal) || line[1].StartsWith("refs/tags/", StringComparison.Ordinal))
                .Select(line => line[0]));
        }

        if (tips.Count == 0)
            return (null, null);
        // A remote may only have moved on from these commits, which takes its new history to tell.
        try
        {
            for (var i = 0; i < remotes.Length; i++)
                if (RemoteGit.Fetch(folder, isolated: false, [.. _at, "-c", "gc.auto=0", "-c", "maintenance.auto=false", "fetch", "--quiet", "--refmap=", "--no-tags", "--no-write-fetch-head",
                        "--no-recurse-submodules", "--", remotes[i], $"+refs/heads/*:{Fetched}{i}/heads/*", $"+refs/tags/*:{Fetched}{i}/tags/*"]) is { Ok: false } failed)
                    return Unanswered(remotes[i], failed);
            return (Lines(["rev-list", "-n", "1", .. tips, "--not", $"--glob={Fetched}*"]).Length > 0 ? "has commits its remotes no longer hold" : null, null);
        }
        finally
        {
            DropFetched();
        }
    }

    // Git keeps a submodule's commits apart from its folder, so removing only that would leave them to be asked about again.
    private (string? Problem, string? Advice) Unanswered(string remote, GitResult failed)
    {
        var kept = Git("rev-parse", "--absolute-git-dir").Text.Trim();
        // One that a clone keeps elsewhere stays, and its commits with it.
        var places = PathContainment.Within(kept, folder) || !Goes(kept) ? folder : $"{folder} and {kept}";
        return ($"could not be compared with its remote {remote} ({failed.ErrorLine})", $"run this again when it answers, or remove {places} yourself");
    }

    // Also what a run killed while it asked has left.
    private void DropFetched()
    {
        foreach (var name in Lines("for-each-ref", "--format=%(refname)", Fetched))
            Git("update-ref", "--no-deref", "-d", name);
    }

    // Its remotes hold its commits as they were written, whatever its own replace refs and grafts say.
    private GitResult Git(params string[] args) => GitRunner.RunAsWritten(folder, [.. _at, .. args]);

    private string[] Lines(params string[] args) =>
        Git(args) is { Ok: true } result ? result.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : throw new InvalidDataException($"git {args[0]} failed in {folder}");
}
