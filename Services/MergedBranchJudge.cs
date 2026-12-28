namespace DynaDocs.Services;

/// <summary>
/// Decides whether a removed worktree's local branch may go: when its tip is reachable from
/// <c>origin/&lt;default&gt;</c>, or when merging the tip into it changes nothing, as after a squash or rebase
/// merge (<see cref="AutomaticMerge"/> gives exactly origin's tree); a git that cannot tell keeps the branch. A real run fetches once, before the first verdict, and
/// keeps every branch when origin gives no answer in time or the fetch fails. That fetch writes <c>refs/remotes/origin/</c> only: a mirror's own setting would have it
/// replace the user's branches, and others their tags or notes, with what origin has. It prunes nothing, since a copy can be the last thing that names a commit; a dry run fetches nothing and judges the last fetch.
/// Where origin's fetch setting keeps no such copies, or none of its default branch, nothing shows what origin has: a copy here holds no commit, and every branch stays, in a dry run too. The
/// default branch is the one origin advertises now (<c>git ls-remote --symref origin HEAD</c>), so a
/// stale local <c>origin/HEAD</c> never decides; only when origin cannot answer does it stand in.
/// </summary>
internal sealed class MergedBranchJudge(string repository, bool dryRun)
{
    private string? _target;
    private string? _unavailable;
    private bool _prepared;

    /// <summary>
    /// The copy of origin's default branch, which holds a commit as long as origin does; null when the fetch setting does not take
    /// that branch, and when origin did not say in a real run which one it is, since a stand-in may be a branch it has dropped.
    /// A dry run goes by what it finds.
    /// </summary>
    public string? DefaultCopy
    {
        get
        {
            Prepare();
            return _target != null && (dryRun || OriginAnswered) ? "refs/remotes/" + _target : null;
        }
    }

    /// <summary>The branch origin's default is, as this run judges by it, or null when it judges by none.</summary>
    public string? DefaultBranchName
    {
        get
        {
            Prepare();
            return _target?["origin/".Length..];
        }
    }

    /// <summary>Whether origin itself said, in this run, which branch is its default, or that it has none.</summary>
    public bool OriginAnswered { get; private set; }

    /// <summary>The verdict and its reason, such as <c>merged into origin/master</c>.</summary>
    public (bool Delete, string Reason) Judge(string tip)
    {
        Prepare();
        if (_target == null)
            return (false, _unavailable!);

        if (Git("merge-base", "--is-ancestor", tip, _target).Ok)
            return (true, $"merged into {_target}{Staleness}");
        var unavailable = MergeChangesNothing(tip, out var contentMerged);
        if (unavailable != null)
            return (false, $"not merged into {_target}{Staleness}; the squash check failed: {unavailable}");
        return contentMerged
            ? (true, $"no changes left to merge into {_target}{Staleness}")
            : (false, $"not merged into {_target}{Staleness}");
    }

    // Whether merging tip (a full hash) into the target yields the target's own tree; the reason when git cannot tell.
    private string? MergeChangesNothing(string tip, out bool unchanged)
    {
        unchanged = false;
        var target = Git("rev-parse", "--verify", "--quiet", $"{_target}^{{commit}}");
        var targetTree = Git("rev-parse", "--verify", "--quiet", $"{_target}^{{tree}}");
        if (new[] { target, targetTree }.FirstOrDefault(result => !result.Ok) is { } failed)
            return failed.ErrorLine;

        string? mergeBase = null;
        if (Git("rev-parse", "--is-shallow-repository").Text.Trim() != "false")
        {
            (mergeBase, var unsure) = SureBase(target.Text.Trim(), tip);
            if (mergeBase == null)
                return unsure;
        }

        // A conflicted merge has no tree: the tip holds changes origin does not.
        var merge = AutomaticMerge.Of(repository, target.Text.Trim(), tip, mergeBase);
        unchanged = merge.Tree == targetTree.Text.Trim();
        return merge.Error == null ? null : string.Join(' ', merge.Error.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    // The one merge base of two commits in a shallow clone, or why a better one may lie past the end of the history: from an older
    // base, a change that the branch takes back looks like no change at all. None does when no commit after the base ends it. A fetch
    // can move that end meanwhile, so it must be the same before the base is looked for and after the walk.
    private (string? Base, string? Unsure) SureBase(string target, string tip)
    {
        string[] Lines(params string[] args) => Git(args) is { Ok: true } found
            ? found.Text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : [];

        var path = Lines("rev-parse", "--path-format=absolute", "--git-path", "shallow").SingleOrDefault();
        var ends = Ends(path);
        var bases = Lines("merge-base", "--all", target, tip);
        var since = bases is [var only] ? Lines("rev-list", target, tip, "--not", only) : [];
        if (ends == null || ends != Ends(path))
            return (null, "a fetch changed where this shallow clone's history ends while it ran");
        return since.Length > 0 && !since.Intersect(ends.Value.Commits.Split('\n')).Any() ? (bases[0], null)
            : (null, "this shallow clone lacks history it needs, which git fetch --unshallow origin brings");
    }

    // With the time of writing, so an end that was moved and moved back shows too. Null when the history is whole by now.
    private static (DateTime Written, string Commits)? Ends(string? shallow)
    {
        try
        {
            return shallow == null ? null : (File.GetLastWriteTimeUtc(shallow), File.ReadAllText(shallow));
        }
        catch (FileNotFoundException)
        {
            return null;
        }
    }

    // Origin's history is its commits, not what this checkout makes of them.
    private GitResult Git(params string[] args) => GitRunner.RunAsWritten(repository, args);

    private string Staleness => dryRun ? " as of the last fetch" : "";

    private void Prepare()
    {
        if (_prepared)
            return;
        _prepared = true;

        if (Git("remote", "get-url", "origin") is { Ok: false } address)
        {
            // Exit 2 is git's own "No such remote"; the user's config can hold settings for one all the same.
            _unavailable = address.ExitCode == 2 ? "no origin remote" : $"git cannot read origin's settings: {address.ErrorLine}";
            return;
        }

        var copies = Git("config", "--get-all", "remote.origin.fetch").Text
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(setting => setting.StartsWith('^') || setting.Contains(":refs/remotes/origin/", StringComparison.Ordinal)).ToArray();
        if (copies.All(setting => setting.StartsWith('^')))
        {
            _unavailable = $"origin's fetch setting keeps no copy of its branches in refs/remotes/origin/{NextStep}";
            return;
        }

        // Asked first: a remote that is away holds a question for a shorter time than a fetch.
        var advertised = RemoteGit.Ask(repository, isolated: false, "ls-remote", "--symref", "origin", "HEAD");
        OriginAnswered = advertised.Ok;
        if (!dryRun)
        {
            if (advertised.TimedOut)
            {
                _unavailable = $"origin did not answer ({advertised.ErrorLine})";
                return;
            }

            var fetch = RemoteGit.Fetch(repository, isolated: false, ["-c", "gc.auto=0", "-c", "maintenance.auto=false", "fetch", "--no-prune", "--no-tags",
                "--refmap=", "--no-write-fetch-head", "--no-recurse-submodules", "origin", .. copies]);
            if (!fetch.Ok)
            {
                _unavailable = $"git fetch origin failed: {fetch.ErrorLine}";
                return;
            }
        }

        var target = DefaultBranch(advertised);
        if (target == null)
            _unavailable = advertised.Ok ? "origin has no default branch that has a copy here"
                : $"origin did not answer ({advertised.ErrorLine}), and no origin/HEAD here says which branch is its default";
        else if (!Taken(copies, target))
            _unavailable = $"origin's fetch setting does not take its default branch, so {target} here may be out of date{NextStep}";
        else
            _target = target;
    }

    private const string NextStep = "; delete the branch yourself once origin has its commits";

    // Whether a fetch by these settings brings the copy up to date with the branch of that name on origin. A line that does not
    // spell out both full names, as Git reads them, counts as one that does not. A ^ line leaves out what it matches by its full name,
    // and one that Git cannot read ends every question to origin and every fetch.
    private static bool Taken(string[] settings, string target)
    {
        var branch = "refs/heads/" + target[(target.IndexOf('/') + 1)..];
        return !settings.Any(setting => setting.StartsWith('^') && Matched(setting[1..], branch) != null)
            && settings.Any(setting => Brings(setting, branch, "refs/remotes/" + target));
    }

    // Git takes one leading +; a second one belongs to the name, which then matches nothing.
    private static bool Brings(string setting, string branch, string copy) =>
        (setting.StartsWith('+') ? setting[1..] : setting).Split(':') is [var source, var destination]
        && source.Contains('*') == destination.Contains('*')
        && Matched(source, branch) is { } part && destination.Replace("*", part, StringComparison.Ordinal) == copy;

    // What the star of a refspec's side stands for in the name, or null when the side does not match it.
    private static string? Matched(string side, string name)
    {
        if (side.Split('*') is not [var before, var after])
            return side == name ? "" : null;
        return name.Length >= before.Length + after.Length && name.StartsWith(before, StringComparison.Ordinal) && name.EndsWith(after, StringComparison.Ordinal)
            ? name[before.Length..^after.Length] : null;
    }

    private string? DefaultBranch(GitResult advertised)
    {
        if (advertised.Ok)
            return AdvertisedHead(advertised.Text);
        var head = Git("symbolic-ref", "--quiet", "--short", "refs/remotes/origin/HEAD");
        return head.Ok ? head.Text.Trim() : null;
    }

    // "ref: refs/heads/main<TAB>HEAD" names the default; origin answering without it has none.
    private string? AdvertisedHead(string listing)
    {
        const string prefix = "ref: refs/heads/";
        const string suffix = "\tHEAD";
        var line = listing.ReplaceLineEndings("\n").Split('\n')
            .FirstOrDefault(entry => entry.StartsWith(prefix, StringComparison.Ordinal) && entry.EndsWith(suffix, StringComparison.Ordinal));
        if (line == null)
            return null;
        var branch = "origin/" + line[prefix.Length..^suffix.Length];
        return Exists(branch) ? branch : null;
    }

    private bool Exists(string reference) =>
        Git("rev-parse", "--verify", "--quiet", reference).Ok;
}
