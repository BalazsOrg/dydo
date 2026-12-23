namespace DynaDocs.Services;

using DynaDocs.Utils;

/// <summary>
/// One Git repository that goes when a worktree does: a submodule, a clone, or (<paramref name="stored"/>) only the
/// git directory of a submodule that is no longer checked out. No archive holds its commits, so it says what its
/// remotes lack: a change that is not committed, or a commit named by a HEAD or any ref of its own other than the
/// copies it keeps of its remotes' refs. A copy can outlive what it copies, so a real run asks the remotes, which hold
/// what their branches and tags reach; a dry run goes by the copies. A remote inside one of the
/// <paramref name="going"/> folders goes too, so it holds nothing.
/// </summary>
internal sealed class InnerRepository(string folder, bool stored, IReadOnlyList<string> going)
{
    private const string Fetched = "refs/dydo-asked/";
    private static readonly string[] Copies = [Fetched, "refs/dydo-fetch/", "refs/remotes/", "refs/prefetch/"];

    // A stored one may name a checkout that is gone, which git would refuse to start from.
    private readonly string[] _at = stored ? ["--git-dir=.", "--work-tree=."] : [];

    /// <summary>What it holds that would be lost, or null; and whether that is only because a remote did not answer.</summary>
    public (string? Problem, bool Unanswered) Work(bool askRemotes)
    {
        if (Changes() is { } changes)
            return (changes, false);
        var remotes = Lines("remote");
        var outside = remotes.Where(remote => !GoesToo(remote)).ToArray();
        if (askRemotes)
            DropFetched();
        var heads = Heads();
        var unpushed = Git(["rev-list", "-n", "1", .. heads, .. Copies.Select(space => $"--exclude={space}*"), "--all",
            "--not", .. remotes.Except(outside).Select(remote => $"--exclude={remote}/*"), "--remotes"]);
        if (!unpushed.Ok)
            return ($"could not be checked ({unpushed.ErrorLine})", false);
        if (unpushed.Text.Trim().Length > 0)
            return ("has commits on no remote ref" + (outside.Length < remotes.Length ? ", not counting a remote inside this worktree" : ""), false);
        return askRemotes ? NoLongerHeld(heads, outside) : (null, false);
    }

    private string? Changes()
    {
        if (stored)
            return !File.Exists(Path.Combine(folder, "index")) ? null : Git("diff", "--cached", "--quiet") switch
            {
                { ExitCode: 0 } => null,
                { ExitCode: 1 } => "has staged changes",
                var failed => $"could not be checked ({failed.ErrorLine})"
            };
        if (Git("rev-parse", "--is-bare-repository").Text.Trim() == "true")
            return null;
        var status = Git("status", "--porcelain", "--untracked-files=normal", "--ignore-submodules=none");
        if (!status.Ok)
            return $"could not be checked ({status.ErrorLine})";
        return status.Text.Length > 0 || HiddenEdits() ? "has uncommitted or untracked changes" : null;
    }

    // status believes assume-unchanged and skip-worktree; ls-files marks those files with a small letter or an S.
    private bool HiddenEdits()
    {
        if (!Git("ls-files", "-v", "-z").Entries.Any(entry => entry[0] == 'S' || char.IsLower(entry[0])))
            return false;
        using var snapshot = UncommittedSnapshot.Take(folder, "HEAD");
        return snapshot.Tracked.Count > 0;
    }

    // Its own HEAD and those of worktrees it has; all zeros is a branch with no commit yet.
    private string[] Heads() =>
        [.. Lines("worktree", "list", "--porcelain").Where(line => line.StartsWith("HEAD ", StringComparison.Ordinal)).Select(line => line[5..])
            .Append(Git("rev-parse", "--verify", "--quiet", "HEAD").Text.Trim()).Where(head => head.Trim('0').Length > 0).Distinct()];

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
        var place = common is { Ok: true } ? common.Text.Trim() : path;
        return going.Any(root => PathContainment.Within(place, root));
    }

    // Nothing of the repository's own changes: fetching the ordinary way would drop or move the very refs in question.
    private (string? Problem, bool Unanswered) NoLongerHeld(string[] heads, string[] remotes)
    {
        var tips = Lines("for-each-ref", "--format=%(objectname) %(refname)").Select(line => line.Split(' ', 2))
            .Where(tip => !Copies.Any(space => tip[1].StartsWith(space, StringComparison.Ordinal))).Select(tip => tip[0]).Concat(heads).ToHashSet();
        foreach (var remote in remotes)
        {
            if (tips.Count == 0)
                break;
            var refs = Git("ls-remote", "--", remote);
            if (!refs.Ok)
                return Unanswered(remote, refs);
            tips.ExceptWith(refs.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(line => line.Split('\t'))
                .Where(line => line[1].StartsWith("refs/heads/", StringComparison.Ordinal) || line[1].StartsWith("refs/tags/", StringComparison.Ordinal))
                .Select(line => line[0]));
        }

        if (tips.Count == 0)
            return (null, false);
        // A remote may only have moved on from these commits, which takes its new history to tell.
        try
        {
            for (var i = 0; i < remotes.Length; i++)
                if (Git("-c", "gc.auto=0", "-c", "maintenance.auto=false", "fetch", "--quiet", "--refmap=", "--no-tags", "--no-write-fetch-head",
                        "--no-recurse-submodules", "--", remotes[i], $"+refs/heads/*:{Fetched}{i}/heads/*", $"+refs/tags/*:{Fetched}{i}/tags/*") is { Ok: false } failed)
                    return Unanswered(remotes[i], failed);
            return (Lines(["rev-list", "-n", "1", .. tips, "--not", $"--glob={Fetched}*"]).Length > 0 ? "has commits its remotes no longer hold" : null, false);
        }
        finally
        {
            DropFetched();
        }
    }

    private static (string? Problem, bool Unanswered) Unanswered(string remote, GitResult failed) =>
        ($"could not be compared with its remote {remote} ({failed.ErrorLine})", true);

    // Also what a run killed while it asked has left.
    private void DropFetched()
    {
        foreach (var name in Lines("for-each-ref", "--format=%(refname)", Fetched))
            Git("update-ref", "--no-deref", "-d", name);
    }

    private GitResult Git(params string[] args) => GitRunner.Run(folder, [.. _at, .. args]);

    private string[] Lines(params string[] args) =>
        Git(args) is { Ok: true } result ? result.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            : throw new InvalidDataException($"git {args[0]} failed in {folder}");
}
