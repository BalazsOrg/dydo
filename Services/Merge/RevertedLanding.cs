namespace DynaDocs.Services.Merge;

using static CommitSha;

/// <summary>
/// A branch landing again after the target took its earlier merge out (4.0.0 spec R22, DR 065 §14). git counts the earlier
/// commits as merged, so a clean merge of the repair alone would leave the original change out without a word.
/// What the files hold decides, never what a message claims. Bringing the change back in the merge itself would
/// land a tree no reviewer saw, and not the automatic one, so the merge is refused until the branch does.
/// </summary>
internal static class RevertedLanding
{
    private const int Shown = 5;

    /// <param name="branch">The PR's branch: only its own landings count, never those of a ticket it is built on.</param>
    public static void Refuse(ICommitGraph commits, string target, string branch, string pin, string head)
    {
        commits.Require(pin, head);
        foreach (var landing in commits.LandedFrom(pin, branch))
        {
            if (commits.Read(landing).Parents is not [var parent, var landed] || !commits.Contains(head, landed))
                continue;
            var files = commits.LeftOut((parent, landing), pin, head);
            if (files.Count > 0)
                throw MergeStop.Refused($"{target} no longer holds what this branch landed in {Short(landing)}, and this merge would not bring it back: "
                    + string.Join(", ", files.Take(Shown)) + (files.Count > Shown ? $" and {files.Count - Shown} more" : "")
                    + $"; merge {target} into the ticket branch, git revert there the commit that took it out (git log {target} -- <file> names it), and get the result a new Review; "
                    + "if it is meant to stay out, land the rest from a branch of another name");
        }
    }
}
