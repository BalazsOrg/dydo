namespace DynaDocs.Services.Merge;

using static CommitSha;

/// <summary>
/// A branch landing again after the target reverted its merge (4.0.0 spec R22, DR 065 §14). git counts the reverted
/// commits as merged, so a clean merge of the repair alone would leave the original change out without a word,
/// also when the branch has synced the revert in and been reviewed since. Reverting the revert in the merge itself
/// would land a tree no reviewer saw, and not the automatic one, so the merge is refused until the branch reverts it.
/// </summary>
internal static class RevertedLanding
{
    /// <param name="branch">The PR's branch: only its own landings count, never those of a ticket it is built on.</param>
    public static void Refuse(ICommitGraph commits, string target, string branch, string pin, string head)
    {
        commits.Require(pin, head);
        foreach (var landing in commits.LandedFrom(pin, branch))
        {
            if (commits.Read(landing).Parents is not [_, var landed] || !commits.Contains(head, landed))
                continue;
            var reverts = commits.RevertsSince(landing, pin, head).ToLookup(entry => entry.Reverted, entry => entry.Revert);
            if (Standing(reverts, landing) is { } revert)
                throw MergeStop.Refused($"{target} reverted {Short(landing)}, this branch's earlier merge, in {Short(revert)}, and nothing reverts that, so merging would leave "
                    + $"the reverted change out; merge {target} into the ticket branch, git revert {Short(revert)} there, and get the result a new Review");
        }
    }

    // The revert that holds for the commit: one that no standing revert has undone in turn.
    private static string? Standing(ILookup<string, string> reverts, string commit) =>
        reverts[commit].FirstOrDefault(revert => Standing(reverts, revert) == null);
}
