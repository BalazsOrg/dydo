namespace DynaDocs.Services;

using DynaDocs.Utils;

internal sealed class InnerRepository(string folder, bool stored, IReadOnlyList<string> going)
{
    private const string Fetched = "refs/dydo-asked/";
    private static readonly string[] Copies = [Fetched, "refs/dydo-fetch/", "refs/remotes/", "refs/prefetch/"];

    private readonly string[] _at = GitLocation(stored);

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

    public string State() => string.Join('\n', [Uncommitted().Problem ?? "", .. Lines("worktree", "list", "--porcelain"),
        .. Lines("for-each-ref", "--format=%(objectname) %(refname)").Where(line => !line.Contains(' ' + Fetched, StringComparison.Ordinal))]);

    public IReadOnlyList<string> OnlyLogged()
    {
        var lost = Lines(["rev-list", "--parents", "--ignore-missing", "--reflog", "--not", .. Heads(Lines("worktree", "list", "--porcelain")), "--all"]).Select(line => line.Split(' ')).ToList();
        var reached = lost.SelectMany(line => line.Skip(1)).ToHashSet();
        return [.. lost.Select(line => line[0]).Where(commit => !reached.Contains(commit))];
    }

    private static string[] GitLocation(bool stored) => stored ? ["--git-dir=.", "--work-tree=."] : [];

    // QUIRK(Git): status says nothing of what a paused operation has put aside, nor of what a clean filter left out of a file.
    private (string? Problem, string? Advice) Uncommitted()
    {
        const string elsewhere = "is set to read another place (core.worktree, core.bare or commondir), so Git does not tell all that is in it";
        var asked = Git("rev-parse", "--absolute-git-dir");
        if (!asked.Ok)
            return ($"could not be checked ({asked.ErrorLine})", null);
        var own = asked.Text.TrimEnd('\r', '\n');
        var common = Git("rev-parse", "--path-format=absolute", "--git-common-dir").Text.TrimEnd('\r', '\n');
        if (common.Length == 0 || !PathContainment.Same(own, common) && !PathContainment.Same(Path.GetDirectoryName(own)!, Path.Combine(common, "worktrees")))
            return (elsewhere, null);
        if (LinkedWorktree.Records(own).Prepend(own).Select(SafeDeleteRepository.InProgress).FirstOrDefault(found => found != null) is { } operation)
            return ($"is in the middle of a Git operation ({operation}) that can hold changes", "finish or abort it first");
        if (File.Exists(Path.Combine(own, "locked")))
            return ("is a locked worktree of another repository", "unlock it there first");
        var standard = Path.Combine(common, "lfs");
        var storage = LfsStorage(common) ?? standard;
        if (HoldsObjects(standard) || storage != standard && HoldsObjects(storage))
            return ("has local Git LFS objects whose upload cannot be verified", "move the LFS objects folder outside this worktree and set lfs.storage in that repository to the folder's new parent");
        if (Changes(elsewhere) is { } changes)
            return (changes, null);
        if (stored || UnstoredBytes.In(folder, Git, storage).FirstOrDefault() is not { } item)
            return (null, null);
        return item.Lfs
            ? ($"has no verified copy of {item.Name} in its Git LFS store", "save the file outside this worktree and set lfs.storage to an outside store with the matching object")
            : ($"has a part of {item.Name} that is not committed, since a Git filter leaves it out", "copy that file out, then delete it and check it out again, first");
    }

    private string? LfsStorage(string common)
    {
        var storage = Git("config", "--path", "--get", "lfs.storage");
        if (storage.ExitCode is not (0 or 1))
            throw new InvalidDataException($"git could not read lfs.storage: {storage.ErrorLine}");
        var path = storage.Text.TrimEnd('\r', '\n');
        return path.Length == 0 ? null : Path.GetFullPath(path, common);
    }

    private bool HoldsObjects(string storage)
    {
        var objects = Path.Combine(storage, "objects");
        return Directory.Exists(objects) && Goes(PathContainment.Real(objects)) && Directory.EnumerateFiles(objects, "*",
            new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = false, AttributesToSkip = FileAttributes.ReparsePoint }).Any();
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

    private string[] Heads(string[] worktrees) =>
        [.. worktrees.Where(line => line.StartsWith("HEAD ", StringComparison.Ordinal)).Select(line => line[5..])
            .Append(Git("rev-parse", "--verify", "--quiet", "HEAD").Text.Trim()).Where(head => head.Trim('0').Length > 0).Distinct()];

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
        if (url.Length == 0 || colon >= 0 && !drive && !url[..colon].Contains('/'))
            return false;
        var path = Path.GetFullPath(url, folder);
        var common = Directory.Exists(path) ? GitRunner.Run(path, "rev-parse", "--path-format=absolute", "--git-common-dir") : null;
        return Goes(common is { Ok: true } ? common.Text.Trim() : path);
    }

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
        // QUIRK(Git): rev-list peels an annotated tag to its commit, losing the tag's own message.
        var tag = Lines("for-each-ref", "--format=%(objectname) %(objecttype) %(refname:strip=2)", "refs/tags")
            .Select(line => line.Split(' ', 3)).FirstOrDefault(entry => entry[1] == "tag" && tips.Contains(entry[0]));
        if (tag != null)
            return ($"has an annotated tag {tag[2]} that its remotes do not hold", "push the tag or save it elsewhere first");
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

    private (string? Problem, string? Advice) Unanswered(string remote, GitResult failed)
    {
        var kept = Git("rev-parse", "--absolute-git-dir").Text.Trim();
        var places = PathContainment.Within(kept, folder) || !Goes(kept) ? folder : $"{folder} and {kept}";
        return ($"could not be compared with its remote {remote} ({failed.ErrorLine})", $"run this again when it answers, or remove {places} yourself");
    }

    private void DropFetched()
    {
        foreach (var name in Lines("for-each-ref", "--format=%(refname)", Fetched))
            Git("update-ref", "--no-deref", "-d", name);
    }

    private GitResult Git(params string[] args) => GitRunner.RunAsWritten(folder, [.. _at, .. args]);

    private string[] Lines(params string[] args) =>
        Git(args) is { Ok: true } result ? result.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : throw new InvalidDataException($"git {args[0]} failed in {folder}");
}
