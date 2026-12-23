namespace DynaDocs.Services.Merge;

using static CommitSha;

/// <summary>
/// The tree a PR's merge must land: git's automatic merge of the pinned target and the head (4.0.0 spec R19, R23), so
/// nobody shapes the merge into the target by hand. Merges among the PR's own commits, resolved by hand or
/// not, are the ticket's work, and the PASS on the head covers them: their parents cannot show on which branch they were made.
/// </summary>
internal static class CombinedTree
{
    public static string Of(ICommitGraph commits, string target, string pin, string head)
    {
        commits.Require(pin, head);
        var combined = commits.Merge(pin, head);
        return combined.Tree
            ?? throw MergeStop.Refused($"{Short(head)} conflicts with {target} in {string.Join(", ", combined.Conflicts)}; the change's own captain "
                + $"resolves it on its branch: merge {target} into the ticket branch, resolve it there, and get the resolution a new Review");
    }
}
