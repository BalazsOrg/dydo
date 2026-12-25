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
        if (DoorLine.OneWay(pull.Body) is { } oneWay)
            throw MergeStop.Refused($"PR #{_number}'s body says one-way, so it lands on {pull.Base} by the user's click; a two-way PR's body says that nowhere: '{oneWay}'");
        var again = DoorLine.Again(pull.Body);
        if (again != null || !DoorLine.OpensTwoWay(pull.Body))
            throw MergeStop.Refused($"PR #{_number} does not clearly declare itself two-way, so it lands on {pull.Base} by the user's click; "
                + "a two-way PR's body opens with '**Door:** two-way', alone or followed by a full stop, and has the words door and two-way nowhere else"
                + (again == null ? "" : $": '{again}'"));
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
            .Where(path => IsConfig(path) || guarded.Any(entry => Covers(entry, path) || Covers(Plain(entry), Plain(path)))).ToList();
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

    // dydo reads the nearest dydo.json above the folder it runs in, so one in any folder is a config. A file system that
    // folds case reads a long s (U+017F) as s, and some skip invisible characters, none of which is ASCII.
    private static bool IsConfig(string path) => string.Concat(path[(path.LastIndexOf('/') + 1)..].Replace('\u017F', 's').Where(char.IsAscii))
        .Equals(ConfigFileLocator.FileName, StringComparison.OrdinalIgnoreCase);

    // The entry itself, or anything below it. In a path from git a backslash is part of a name, and so is a line end.
    private static bool Covers(string entry, string path)
    {
        var glob = PathUtils.NormalizePath(entry).TrimEnd('/');
        var plain = path.Replace('\\', '_').Replace('\n', '_');
        return GlobMatcher.IsMatch(plain, glob) || GlobMatcher.IsMatch(plain, glob + "/**");
    }

    // The name without its disguises, an accented letter in one form. U+FFFE is no character, and .NET refuses to compose it.
    private static string Plain(string name) => Disguise.Undone(name).Replace('\uFFFE', '\uFFFD').Normalize();

    // What lands is the head against the target's tip; what was reviewed is the commit against the base its PASS names. The
    // two show the same only while that base holds all the commit holds of the target. With two merge bases, a diff from the
    // merge base shows what the commit did to one of them alone.
    private void CheckReviewSaw(string reviewedBase, string commit, string target)
    {
        var shared = _commits.MergeBases(commit, _pin);
        if (shared.Count > 1)
            throw MergeStop.Refused($"the PASS for {Short(commit)} is on a commit that shares more than one newest commit with {target} ({string.Join(" and ", shared.Select(Short))}), "
                + $"so a diff can hide what its merges dropped; it needs a new Review of the head {Short(_sha)} against {Short(_pin)}");
        if (shared.FirstOrDefault(one => !_commits.Contains(reviewedBase, one)) is { } unseen)
            throw MergeStop.Refused($"the PASS for {Short(commit)} reviewed against {Short(reviewedBase)}, but {Short(commit)} already holds {target} up to {Short(unseen)}, "
                + $"so the review could not see what that merge changed; it needs a new Review against {Short(unseen)}");
    }

    private bool GathersPrs(PullRequest pull) => FeatureBranch.IsValid(pull.HeadRef, _checkout.Root);

    private void CheckUnchanged(PullRequest pull)
    {
        if (ReadPull() != pull)
            throw MergeStop.Refused($"PR #{_number} changed while it was checked; nothing merged - rerun");
    }

    private void SayWhatWasNotChecked(PullRequest pull)
    {
        if (GathersPrs(pull))
            Console.WriteLine($"note: not checked: the user's acceptance of {pull.HeadRef} at its landing walkthrough, which comes before this merge");
    }
}
