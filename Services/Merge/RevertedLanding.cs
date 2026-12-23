namespace DynaDocs.Services.Merge;

using System.Text.RegularExpressions;
using static CommitSha;

/// <summary>
/// Work that landed, was reverted on the target and now comes again (4.0.0 spec R22, DR 065 §14). git counts the
/// reverted commits as merged, so a clean merge leaves them out and says nothing. Each of the branch's own commits the
/// target holds is asked whether a revert of it, or of a merge that carried it, still stands; a restore is asked the
/// same. What a commit changes decides; a message that claims a revert can only refuse, since a claimed restore may
/// restore nothing.
/// </summary>
internal sealed partial class RevertedLanding
{
    private const int Shown = 10;

    private readonly ICommitGraph _commits;
    private readonly LandedHistory _history;
    private readonly Lazy<IReadOnlyDictionary<string, IReadOnlyList<FileChange>>> _changes;
    private readonly List<Claim> _claims;
    private readonly Dictionary<string, IReadOnlyList<string>> _exact = [];
    private readonly Dictionary<string, HashSet<string>> _standing = [];

    private RevertedLanding(ICommitGraph commits, LandedHistory history, params string[] tips)
    {
        _commits = commits;
        _history = history;
        _changes = new(() => commits.Changes(tips));
        _claims = [.. history.Commits.Where(commit => commit.Parents.Count == 1).SelectMany(Claims)];
    }

    public static void Refuse(ICommitGraph commits, string target, string branch, string pin, string head)
    {
        commits.Require(pin, head);
        var history = new LandedHistory(commits.History(pin, head), pin, head, branch);
        var check = new RevertedLanding(commits, history, pin, head);
        var leftOut = history.Commits.Where(commit => history.Own.Contains(commit.Sha) && history.InTarget.Contains(commit.Sha))
            .Select(commit => (Commit: commit, Reverts: check.RevertsOnTheTarget(commit.Sha)))
            .Where(entry => entry.Reverts.Count > 0 && !check.DroppedByTheBranch(entry.Commit.Sha)).ToList();
        if (leftOut.Count == 0)
            return;
        var standing = leftOut.SelectMany(entry => entry.Reverts).ToHashSet();
        throw Refusal(target, branch, [.. leftOut.Select(entry => entry.Commit).Where(commit => commit.Parents.Count == 1)],
            [.. history.Commits.Where(commit => standing.Contains(commit.Sha)).Select(commit => (commit, check.UndoneFrom(commit)))]);
    }

    // A revert among the branch's own commits is its own choice, which its Review saw. One that landed together with what it
    // reverts took nothing from the target, which never held that work.
    private HashSet<string> RevertsOnTheTarget(string own) =>
        StandingOf(ClaimedAgainst(own).Concat(UndoingTheLandingOf(own))
            .Where(revert => _history.InTarget.Contains(revert) && !_history.Own.Contains(revert) && _history.LandingOf(revert) != _history.LandingOf(own)));

    // Work the branch itself reverted, exactly and for as long as that revert is not reverted there too, is not missed.
    private bool DroppedByTheBranch(string own) =>
        _claims.Any(claim => claim.Out.Contains(own) && _history.Own.Contains(claim.Revert) && ExactlyUndoing(claim.Reverted).Contains(claim.Revert) && !DroppedByTheBranch(claim.Revert));

    private HashSet<string> StandingOf(IEnumerable<string> reverts) => [.. reverts.Distinct().SelectMany(Standing)];

    // What keeps a reverted commit out: the revert itself while nothing exactly undid it, or else whatever took any such
    // restore out again, since the last of several may be the one that is gone. A revert of the merge that carried the
    // revert is no restore: what it brings back need not include this. Every step looks at newer commits, so it ends.
    private HashSet<string> Standing(string revert)
    {
        if (_standing.TryGetValue(revert, out var known))
            return known;
        var restores = ExactlyUndoing(revert);
        return _standing[revert] = restores.Count == 0 ? [revert] : StandingOf(restores.SelectMany(restore =>
            ClaimedAgainst(restore).Concat(ExactlyUndoing(restore)).Concat(UndoingTheLandingOf(restore))));
    }

    // Where to undo a revert: on the merge that brought it into the target, so that no other work of its branch comes along,
    // or on the revert itself, where that is always clean, when the merge changed the same lines or already lacks it.
    private string UndoneFrom(LoggedCommit revert) =>
        _history.LandingOf(revert.Sha) is { } landing && _commits.Undone(revert, [landing]) is [{ } tree] && tree != _history[landing].Tree ? landing : revert.Sha;

    private IEnumerable<string> ClaimedAgainst(string commit) => _claims.Where(claim => claim.Out.Contains(commit)).Select(claim => claim.Revert);

    // A landing whose other work changed nothing on the target looks the same undone as one commit of it does, so a revert
    // that names what it reverts, and exactly undoes that, took out no more.
    private IEnumerable<string> UndoingTheLandingOf(string commit) => _history.LandingOf(commit) is not { } landing ? []
        : ExactlyUndoing(landing).Where(revert => !_claims.Any(claim => claim.Revert == revert && !claim.Out.Contains(commit) && ExactlyUndoing(claim.Reverted).Contains(revert)));

    // The later commits that change exactly what a clean git revert of the commit would. One that changes nothing undoes nothing.
    private IReadOnlyList<string> ExactlyUndoing(string commit)
    {
        if (_exact.TryGetValue(commit, out var known))
            return known;
        var later = Touching(commit).Where(one => _history[one.Parents[0]].Tree != one.Tree).ToList();
        var undone = later.Count == 0 ? [] : _commits.Undone(_history[commit], [.. later.Select(one => one.Parents[0])]);
        return _exact[commit] = [.. later.Zip(undone).Where(pair => pair.First.Tree == pair.Second).Select(pair => pair.First.Sha)];
    }

    // The later commits that change a file the commit changed, or one its content may have moved to: a commit that deletes
    // a file may have renamed it to any it adds. Only these can undo the commit, and git tests each of them.
    private IEnumerable<LoggedCommit> Touching(string commit)
    {
        var paths = _history.TakenOutWith(commit).SelectMany(ChangesOf).Select(change => change.Path).ToHashSet();
        foreach (var later in _history.Since(commit))
        {
            var changes = ChangesOf(later.Sha);
            if (!changes.Any(change => paths.Contains(change.Path)))
                continue;
            if (changes.Any(change => change.Status == "D" && paths.Contains(change.Path)))
                paths.UnionWith(changes.Where(change => change.Status == "A").Select(change => change.Path));
            yield return later;
        }
    }

    private IReadOnlyList<FileChange> ChangesOf(string commit) => _changes.Value.GetValueOrDefault(commit, []);

    private IEnumerable<Claim> Claims(LoggedCommit commit) =>
        from match in RevertsRegex().Matches(commit.Message)
        from reverted in _history.Commits
        where reverted.Sha.StartsWith(match.Groups["sha"].Value, StringComparison.OrdinalIgnoreCase)
        select new Claim(commit.Sha, reverted.Sha, _history.TakenOutWith(reverted.Sha));

    private static MergeStop Refusal(string target, string branch, List<LoggedCommit> leftOut, List<(LoggedCommit Commit, string From)> reverts)
    {
        // A branch name may hold characters a shell acts on; such a name is not printed into a command.
        var ticket = PlainNameRegex().IsMatch(branch) ? branch : "<ticket branch>";
        return MergeStop.Refused($"{target} reverted commits this branch builds on, and nothing exactly undoes that; git counts them as merged, so this merge would not bring them back",
        [
            .. leftOut.Take(Shown).Select(commit => $"left out: {Line(commit)}"),
            .. leftOut.Count > Shown ? [$"left out: {leftOut.Count - Shown} more"] : Array.Empty<string>(),
            .. reverts.Select(revert => $"reverted by: {Line(revert.Commit)}"),
            "to land them, run these; resolve and commit any merge that conflicts, then go on:",
            "  git fetch origin",
            .. Enumerable.Reverse(reverts).SelectMany((revert, index) => Restore(revert.Commit, revert.From, index == 0 ? null : reverts[reverts.Count - index].Commit)),
            $"  git merge --no-edit origin/{ticket}",
            $"  git merge --no-edit origin/{target}",
            $"  git push origin HEAD:refs/heads/{ticket}",
            "then get the new head a new Review",
            $"to land only the later commits: rebase them onto origin/{target}, on a branch of another name, and get that a new Review"
        ]);
    }

    // Each revert is undone on a branch of its own, where that is clean; the older restores are merged in.
    private static IEnumerable<string> Restore(LoggedCommit revert, string from, LoggedCommit? older)
    {
        yield return $"  git switch -c restore-{Short(revert.Sha)} {Short(from)}";
        yield return $"  git revert --no-edit {Short(revert.Sha)}";
        if (older != null)
            yield return $"  git merge --no-edit restore-{Short(older.Sha)}";
    }

    private static string Line(LoggedCommit commit) => $"{Short(commit.Sha)} {commit.Subject}";

    // git's own wording, with a full or, under revert.reference, an abbreviated SHA.
    [GeneratedRegex(@"\breverts commit (?<sha>[0-9a-f]{7,64})\b", RegexOptions.IgnoreCase)]
    private static partial Regex RevertsRegex();

    [GeneratedRegex(@"\A[A-Za-z0-9][A-Za-z0-9._/-]*\z")]
    private static partial Regex PlainNameRegex();

    /// <summary>A commit whose message says it reverts another, and all that a revert of that one takes out.</summary>
    private sealed record Claim(string Revert, string Reverted, IReadOnlySet<string> Out);
}
