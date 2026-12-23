namespace DynaDocs.Services.Merge;

using System.Text.RegularExpressions;
using static CommitSha;

/// <summary>
/// Work that landed, was reverted on the target and now comes again (4.0.0 spec R22, DR 065 §14). git counts the
/// reverted commits as merged, so a clean merge leaves them out and says nothing. It is refused until the branch holds
/// a commit that exactly undoes the revert, which its Review then covers. What a commit does decides; a message that
/// claims a revert can only refuse, since a claimed restore may restore nothing.
/// </summary>
internal sealed partial class RevertedLanding
{
    private const int Shown = 10;

    private readonly ICommitGraph _commits;
    private readonly string _pin;
    private readonly string _head;

    private RevertedLanding(ICommitGraph commits, string pin, string head)
    {
        _commits = commits;
        _pin = pin;
        _head = head;
    }

    /// <param name="branch">The PR's branch, whose own last landing counts even when it went on from the target.</param>
    public static void Refuse(ICommitGraph commits, string target, string branch, string pin, string head)
    {
        commits.Require(pin, head);
        var check = new RevertedLanding(commits, pin, head);
        foreach (var landing in commits.Landings(pin, branch, head))
        {
            var brought = commits.Brought(landing);
            var reverts = check.Undoings(landing, [landing, .. brought.Select(commit => commit.Sha)], pin);
            if (reverts.Count > 0)
                throw Refusal(target, landing, brought, [.. commits.Since(landing, pin, head).Where(commit => reverts.Contains(commit.Sha))]);
        }
    }

    // What keeps the commit undone: each later commit in the tips that undoes it, exactly or by its own word, and still stands.
    private HashSet<string> Undoings(string commit, IReadOnlyList<string> names, params string[] tips)
    {
        var later = _commits.Since(commit, tips);
        var exact = _commits.Undoing(commit, later);
        return [.. later.Where(one => exact.Contains(one) || names.Any(name => Claims(one, name))).SelectMany(one => Standing(one.Sha))];
    }

    // Only an exact undo restores. The revert itself stands without one, and what undid the restore stands for it; a restore nothing undid leaves none.
    private HashSet<string> Standing(string revert)
    {
        var restores = _commits.Undoing(revert, _commits.Since(revert, _pin, _head)).Select(restore => Undoings(restore.Sha, [restore.Sha], _pin, _head)).ToList();
        return restores.Count == 0 ? [revert] : restores.MinBy(undoings => undoings.Count)!;
    }

    private static bool Claims(LoggedCommit commit, string reverted) =>
        RevertsRegex().Matches(commit.Message).Any(match => reverted.StartsWith(match.Groups["sha"].Value, StringComparison.OrdinalIgnoreCase));

    private static MergeStop Refusal(string target, string landing, IReadOnlyList<LoggedCommit> brought, IReadOnlyList<LoggedCommit> reverts)
    {
        // A revert that names single commits of the landing took out those; any other took out all of it.
        var named = brought.Where(commit => reverts.Any(revert => Claims(revert, commit.Sha))).ToList();
        var whole = reverts.Any(revert => !brought.Any(commit => Claims(revert, commit.Sha)));
        var missing = whole ? brought : named;
        return MergeStop.Refused($"{target} reverted work of merge {Short(landing)} that this branch builds on; git counts that work as merged, so this merge would leave it out without a word",
        [
            .. missing.Take(Shown).Select(commit => $"left out: {Line(commit)}"),
            .. missing.Count > Shown ? [$"left out: {missing.Count - Shown} more"] : Array.Empty<string>(),
            .. reverts.Select(revert => $"reverted by: {Line(revert)}"),
            $"to land it: git switch -c <new branch> {Short(reverts[0].Sha)}; git revert {string.Join(" ", reverts.Select(revert => Short(revert.Sha)))}; "
                + $"git merge the ticket branch, then {target}; fast-forward the ticket branch to that, and get it a new Review",
            $"to land the rest without it: rebase only the later commits onto {target}, on a branch of another name, and get that a new Review"
        ]);
    }

    private static string Line(LoggedCommit commit) => $"{Short(commit.Sha)} {commit.Subject}";

    // git's own wording, with a full or, under revert.reference, an abbreviated SHA.
    [GeneratedRegex(@"\breverts commit (?<sha>[0-9a-f]{7,64})\b", RegexOptions.IgnoreCase)]
    private static partial Regex RevertsRegex();
}
