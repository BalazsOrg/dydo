namespace DynaDocs.Services.Merge;

using static CommitSha;

/// <summary>
/// A branch landing again after the target reverted its merge (4.0.0 spec R22, DR 065 §14). git counts the reverted
/// commits as merged, so a clean merge of the repair alone would leave the original change out without a word.
/// Reverting the revert in the merge itself would land a tree no reviewer saw, and not the automatic one, so
/// the merge is refused until the branch reverts the revert under a Review.
/// </summary>
internal static class RevertedLanding
{
    /// <param name="branch">The PR's branch, by which a landing the branch has since synced in is known as its own.</param>
    /// <param name="reviewed">The commit the reviewer passed; a revert it holds was in front of the reviewer.</param>
    public static void Refuse(ICommitGraph commits, string target, string branch, string pin, string reviewed)
    {
        commits.Require(pin, reviewed);
        HashSet<string> undone = [];
        foreach (var (revert, reverted) in commits.RevertsSince(reviewed, pin))
        {
            if (undone.Contains(revert))
                continue;
            undone.Add(reverted);
            if (commits.Read(reverted).Parents is [_, var landed] && commits.Contains(reviewed, landed)
                && (!commits.Contains(reviewed, reverted) || commits.Message(reverted).Split('\n')[0].EndsWith("/" + branch, StringComparison.Ordinal)))
                throw MergeStop.Refused($"{target} reverted {Short(reverted)} in {Short(revert)}, and this branch holds what that merge landed, so merging it would "
                    + $"leave the reverted change out; merge {target} into the ticket branch, git revert {Short(revert)} there, and get the result a new Review");
        }
    }
}
