namespace DynaDocs.Services.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Utils;
using static CommitSha;

/// <summary>
/// The route into the default branch without the user's click (4.0.0 spec R26, R27, R29). On top of every rule a
/// feature merge meets, the PR is two-way by its own word and by the paths it changes, its head holds the target's tip,
/// so the head's CI ran on the very tree that lands, and the landing moves the ref only from that tip.
/// </summary>
internal sealed partial class PullRequestMerge
{
    private const string Click = "lands by the user's click";

    // The refusal of every other default branch (DR 061 §2) stands.
    private static bool IsMaster(string name, string defaultBranch) => name is "master" or "main" && name == defaultBranch;

    private void CheckDoor(PullRequest pull)
    {
        if ((_checkout.OriginHead ?? pull.Base) != pull.Base)
            throw MergeStop.Refused($"{pull.Base} is this repository's default branch, but the local origin/HEAD names {_checkout.OriginHead}; "
                + "run git remote set-head origin --auto and rerun");
        if (DoorLine.SaysOneWay(pull.Body))
            throw MergeStop.Refused($"PR #{_number}'s body says one-way, so it lands on {pull.Base} by the user's click; a two-way PR's body says that nowhere");
        if (!DoorLine.IsTwoWay(pull.Body))
            throw MergeStop.Refused($"PR #{_number} does not clearly declare itself two-way, so it lands on {pull.Base} by the user's click; "
                + "a two-way PR's body opens with '**Door:** two-way', alone or followed by a full stop, and has the word door in no later line");
    }

    private void CheckMasterRoute(PullRequest pull, JsonNode branch)
    {
        if (CommitChecks.Unchecked(_github, _repo, _sha, pull.Base, branch) is { } rules)
            throw MergeStop.Refused($"{rules}, which dydo merge does not check; the PR {Click}");
        if (!_commits.Contains(_sha, _pin))
            throw MergeStop.Refused($"{Short(_sha)} does not hold {pull.Base}'s tip {Short(_pin)}, so its CI did not run on what would land; "
                + $"merge origin/{pull.Base} into the branch, wait for its CI and rerun - a clean sync keeps the PASS");
        var guarded = GuardPaths(pull.Base);
        var touched = _commits.ChangedPaths(_pin, _sha)
            .Where(path => path.Equals(ConfigFileLocator.FileName, StringComparison.OrdinalIgnoreCase) || guarded.Any(entry => Covers(entry, path))).ToList();
        if (touched.Count > 0)
            throw MergeStop.Refused($"PR #{_number} changes what guards {pull.Base} ({string.Join(", ", touched.Take(5))}"
                + $"{(touched.Count > 5 ? $" and {touched.Count - 5} more" : "")}), so it is one-way and {Click}");
    }

    // Read from the target's own commit: a PR cannot take itself off the list.
    private IReadOnlyList<string> GuardPaths(string target)
    {
        List<string>? listed = null;
        try
        {
            if (_commits.File(_pin, ConfigFileLocator.FileName) is { } json)
                listed = ConfigService.Parse(json.TrimStart('\uFEFF')).GuardPaths;
        }
        catch (InvalidDataException)
        {
        }
        if (listed == null || listed.Contains(null!))
            throw MergeStop.Refused($"{ConfigFileLocator.FileName} on {target} at {Short(_pin)} holds no readable guardPaths, the list of paths from the project root whose change is one-way; "
                + $"the user decides it, and until {target} has one every PR into it {Click}");
        var files = _commits.Files(_pin);
        return listed.Find(entry => !files.Any(path => Covers(entry, path))) is { } idle
            ? throw MergeStop.Refused($"guardPaths in {ConfigFileLocator.FileName} on {target} at {Short(_pin)} lists '{idle}', which matches no file there and so guards nothing; "
                + $"the user corrects the list, and until then every PR into {target} {Click}")
            : listed;
    }

    // The entry itself, or anything below it. In a path from git a backslash is part of a name, and so is a line end.
    private static bool Covers(string entry, string path)
    {
        var glob = PathUtils.NormalizePath(entry).TrimEnd('/');
        var plain = path.Replace('\\', '_').Replace('\n', '_');
        return GlobMatcher.IsMatch(plain, glob) || GlobMatcher.IsMatch(plain, glob + "/**");
    }

    // What lands is the head against the target's tip; what was reviewed is the commit against the base its PASS names. The
    // two show the same only while that base holds all the commit holds of the target.
    private void CheckReviewSaw(string reviewedBase, string commit, string target)
    {
        if (_commits.MergeBases(commit, _pin).FirstOrDefault(shared => !_commits.Contains(reviewedBase, shared)) is { } unseen)
            throw MergeStop.Refused($"the PASS for {Short(commit)} reviewed against {Short(reviewedBase)}, but {Short(commit)} already holds {target} up to {Short(unseen)}, "
                + $"so the review could not see what that merge changed; it needs a new Review against {Short(unseen)}");
    }

    private bool GathersPrs(PullRequest pull) => FeatureBranch.IsValid(pull.HeadRef, _checkout.Root);

    private void CheckUnchanged(PullRequest pull)
    {
        if (ReadPull() != pull)
            throw MergeStop.Refused($"PR #{_number} changed while it was checked; nothing merged - rerun");
    }

    private void SayWhatWasNotChecked(PullRequest pull, string tree)
    {
        Console.WriteLine($"note: not checked: a green DYTEST receipt for the combined tree {Short(tree)}; dydo merge cannot ask for one yet");
        if (GathersPrs(pull))
            Console.WriteLine($"note: not checked: the user's acceptance of {pull.HeadRef} at its landing walkthrough, which comes before this merge");
    }
}
