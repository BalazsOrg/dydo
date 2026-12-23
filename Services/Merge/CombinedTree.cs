namespace DynaDocs.Services.Merge;

using static CommitSha;

/// <summary>
/// The tree a PR's merge must land: git's automatic merge of the pinned target and the head (4.0.0 spec R23).
/// A conflict is refused, and so is a merge into the target that the PR carries and someone shaped by hand
/// (R19, DR 065 §11): its first parent is a commit of the target, and its tree is not the automatic merge of its
/// parents. A merge of the target into the ticket branch may be resolved by hand; its reviewer judges it.
/// </summary>
internal static class CombinedTree
{
    public static string Of(ICommitGraph commits, string target, string pin, string head)
    {
        commits.Require(pin, head);
        var combined = commits.Merge(pin, head);
        if (combined.Tree == null)
            throw MergeStop.Refused($"{Short(head)} conflicts with {target} in {string.Join(", ", combined.Conflicts)}; the change's own captain "
                + $"resolves it on its branch: merge {target} into the ticket branch, resolve it there, and get the resolution a new Review");

        foreach (var merge in commits.MergesSince(pin, head))
        {
            var (tree, parents) = commits.Read(merge);
            if (commits.Contains(pin, parents[0]) && !IsAutomatic(commits, tree, parents))
                throw MergeStop.Refused($"{Short(merge)} is a hand-shaped merge into {target}: its tree is not git's automatic merge of its parents "
                    + $"{string.Join(" and ", parents.Select(Short))}; re-sync onto the ticket: start the ticket branch again at {Short(parents[1])}, "
                    + $"merge {target} into it, resolve it there, carry over any later work, and get the result a new Review");
        }
        return combined.Tree;
    }

    /// <summary>Whether a merge of exactly two parents holds the tree git gives for them.</summary>
    public static bool IsAutomatic(ICommitGraph commits, string tree, IReadOnlyList<string> parents) =>
        parents.Count == 2 && commits.Merge(parents[0], parents[1]).Tree == tree;
}
