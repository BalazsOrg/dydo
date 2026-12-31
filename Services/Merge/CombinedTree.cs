namespace DynaDocs.Services.Merge;

using static CommitSha;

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
