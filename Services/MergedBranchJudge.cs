namespace DynaDocs.Services;

internal sealed class MergedBranchJudge(string repository, bool dryRun)
{
    private string? _target;
    private string? _unavailable;
    private bool _prepared;

    public string? DefaultCopy
    {
        get
        {
            Prepare();
            return _target != null && (dryRun || OriginAnswered) ? "refs/remotes/" + _target : null;
        }
    }

    public string? DefaultBranchName
    {
        get
        {
            Prepare();
            return _target?["origin/".Length..];
        }
    }

    public bool OriginAnswered { get; private set; }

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

        var merge = AutomaticMerge.Of(repository, target.Text.Trim(), tip, mergeBase);
        unchanged = merge.Tree == targetTree.Text.Trim();
        return merge.Error == null ? null : string.Join(' ', merge.Error.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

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

    private GitResult Git(params string[] args) => GitRunner.RunAsWritten(repository, args);

    private string Staleness => dryRun ? " as of the last fetch" : "";

    private void Prepare()
    {
        if (_prepared)
            return;
        _prepared = true;

        if (Git("remote", "get-url", "origin") is { Ok: false } address)
        {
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

    private static bool Taken(string[] settings, string target)
    {
        var branch = "refs/heads/" + target[(target.IndexOf('/') + 1)..];
        return !settings.Any(setting => setting.StartsWith('^') && Matched(setting[1..], branch) != null)
            && settings.Any(setting => Brings(setting, branch, "refs/remotes/" + target));
    }

    private static bool Brings(string setting, string branch, string copy) =>
        (setting.StartsWith('+') ? setting[1..] : setting).Split(':') is [var source, var destination]
        && source.Contains('*') == destination.Contains('*')
        && Matched(source, branch) is { } part && destination.Replace("*", part, StringComparison.Ordinal) == copy;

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
