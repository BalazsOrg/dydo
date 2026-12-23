namespace DynaDocs.Services.Merge;

using System.Text.RegularExpressions;

/// <summary>
/// The commit graph as git reads it in the project's checkout. A missing commit is fetched by its SHA, which
/// moves no branch, tag or <c>FETCH_HEAD</c>. Local replace refs are ignored, since GitHub merges the commits
/// as they are, and a shallow checkout is refused, since its cut history can hide the merge base.
/// </summary>
internal sealed partial class GitCommitGraph(string root) : ICommitGraph
{
    private static readonly Dictionary<string, string> NoReplacements = new() { ["GIT_NO_REPLACE_OBJECTS"] = "1" };

    public void Require(params string[] commits)
    {
        if (Ask("tell whether the checkout is shallow", "rev-parse", "--is-shallow-repository").Trim() != "false")
            throw MergeStop.Refused($"{root} is a shallow checkout, which cannot show what the merge gives; run git fetch --unshallow and rerun");
        var missing = commits.Where(commit => !Git("cat-file", "-e", commit + "^{commit}").Ok).ToArray();
        if (missing.Length == 0)
            return;
        var fetch = Git(["fetch", "--quiet", "--no-tags", "--no-write-fetch-head", "--no-recurse-submodules", "--no-auto-maintenance", "origin", .. missing]);
        if (!fetch.Ok)
            throw MergeStop.ToolError($"could not fetch {string.Join(" and ", missing.Select(CommitSha.Short))} from origin; nothing merged: {fetch.Error}");
    }

    public bool Contains(string tip, string commit)
    {
        var answer = Git("merge-base", "--is-ancestor", commit, tip);
        return answer.ExitCode is 0 or 1
            ? answer.Ok
            : throw Unanswered($"tell whether {CommitSha.Short(tip)} contains {CommitSha.Short(commit)}", answer);
    }

    public IReadOnlyList<string> LandedFrom(string tip, string branch) =>
        [.. Lines(Ask($"list the merges in {CommitSha.Short(tip)}", "log", "--first-parent", "--merges", "--no-show-signature", "--format=%H%x09%s", tip))
            .Select(line => line.Split('\t', 2))
            .Where(merge => LandedBranchRegex().Match(merge[1]) is { Success: true } subject && subject.Groups["branch"].Value == branch)
            .Select(merge => merge[0])];

    public IReadOnlyList<(string Revert, string Reverted)> RevertsSince(string landing, string tip, string other) =>
        [.. Lines(Ask($"list the reverts since {CommitSha.Short(landing)}", "rev-list", "--grep=^This reverts commit ", tip, other, "^" + landing))
            .SelectMany(revert => RevertedRegex().Matches(Message(revert)).Select(match => (Revert: revert, Reverted: match.Groups["sha"].Value)))];

    public string? LandingOf(string tip, int pullRequest, string head)
    {
        var commits = Lines(Ask($"list the landings in {CommitSha.Short(tip)}", "log", "--first-parent", "--no-show-signature", "--format=%H%x09%P%x09%s", tip, "^" + head))
            .Select(line => line.Split('\t', 3)).ToList();
        var landing = commits.FirstOrDefault(commit => commit[2].StartsWith($"Merge pull request #{pullRequest} from ", StringComparison.Ordinal))
            ?? commits.LastOrDefault(commit => commit[1].Split(' ').Skip(1).Contains(head));
        return landing?[0];
    }

    public string Message(string commit) =>
        Ask($"read {CommitSha.Short(commit)}", "log", "-1", "--no-show-signature", "--format=%B", commit).ReplaceLineEndings("\n");

    public (string Tree, IReadOnlyList<string> Parents) Read(string commit) =>
        Lines(Ask($"read {CommitSha.Short(commit)}", "rev-parse", commit + "^{tree}", commit + "^@")) is [var tree, .. var parents]
            ? (tree, parents)
            : throw MergeStop.ToolError($"git named no tree for {CommitSha.Short(commit)}; nothing merged");

    public AutomaticMerge Merge(string first, string second)
    {
        var merge = AutomaticMerge.Of(root, first, second);
        return merge.Error == null
            ? merge
            : throw MergeStop.ToolError($"git could not merge {CommitSha.Short(first)} and {CommitSha.Short(second)}; nothing merged: {merge.Error}");
    }

    private string Ask(string what, params string[] arguments)
    {
        var answer = Git(arguments);
        return answer.Ok ? answer.Text : throw Unanswered(what, answer);
    }

    private static MergeStop Unanswered(string what, GitResult answer) =>
        MergeStop.ToolError($"git could not {what}; nothing merged: {answer.Error}");

    private GitResult Git(params string[] arguments) => GitRunner.RunIsolated(root, NoReplacements, arguments);

    [GeneratedRegex(@"^This reverts commit (?<sha>[0-9a-f]{40})\b", RegexOptions.Multiline)]
    private static partial Regex RevertedRegex();

    [GeneratedRegex(@"^Merge pull request #\d+ from [^/]+/(?<branch>.+)$")]
    private static partial Regex LandedBranchRegex();

    private static string[] Lines(string text) => text.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
}
