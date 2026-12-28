namespace DynaDocs.Services.Merge;

using static CommitSha;
using static GitHubJson;

/// <summary>The independent review <c>dydo merge</c> needs: which commit it passed, and that its Review ticket says so.</summary>
internal sealed partial class PullRequestMerge
{
    private static readonly HashSet<string> MergeRubrics = ["code", "docs", "merge"];

    /// <summary>The commit the reviewer passed, and each verdict as the trailer names it: the Review's key and the comment's URL.</summary>
    private sealed record Approval(string Commit, IReadOnlyList<string> Verdicts);

    private Approval ApprovedReview(PullRequest pull)
    {
        var verdicts = IndependentReview.Parse(pull.Body);
        var judged = CommitsDownToThePass(verdicts, pull.Base);
        var commit = judged[^1];
        var named = verdicts.Where(verdict => verdict.Pass && Names(verdict.Candidate, commit)).ToList();
        var passes = named.Where(verdict => MergeRubrics.Contains(verdict.Rubric)).ToList();
        if (passes.Count == 0)
            throw MergeStop.Refused($"the PASS for {Short(commit)} is a {named[0].Rubric} review; a merge needs a code, docs or merge PASS");
        // Every PASS the PR claims for the commit has to hold; one good line does not carry a false one.
        var approval = new Approval(commit, [.. passes.Select(pass => TicketVerdict(pass, judged)).Distinct()]);
        foreach (var pass in passes)
            CheckReviewedBase(pass, commit, pull.Base);
        if (commit != _sha)
            Console.WriteLine($"note: the PASS names {Short(commit)}; every later commit is a clean sync from {pull.Base}");
        return approval;
    }

    // A PASS on an ancestor stands while every later commit is a clean sync (4.0.0 spec R24): from the head, first
    // parent by first parent, to the commit a PASS names. A FAIL for any commit on the way refuses.
    private List<string> CommitsDownToThePass(List<ReviewVerdict> verdicts, string target)
    {
        List<string> judged = [];
        for (var commit = _sha; ;)
        {
            judged.Add(commit);
            if (verdicts.Any(verdict => !verdict.Pass && Names(verdict.Candidate, commit)))
                throw MergeStop.Refused($"the review section also holds a FAIL for {Short(commit)}");
            if (verdicts.Any(verdict => verdict.Pass && Names(verdict.Candidate, commit)))
                return judged;
            commit = SyncedCommit(verdicts, commit, target);
        }
    }

    // The first parent of a clean sync; anything else needs a Review of its own.
    private string SyncedCommit(List<ReviewVerdict> verdicts, string commit, string target)
    {
        var found = verdicts.Where(verdict => verdict is { Pass: true, Candidate: not null })
            .Select(verdict => $"found PASS for {Short(verdict.Candidate!)}").Distinct().ToList();
        if (found.Count == 0)
            throw NoPass(found);
        _commits.Require(_pin, _sha);
        var (tree, parents) = _commits.Read(commit);
        // An ordinary head without a PASS is the plain case, which the refusal already says.
        if (parents.Count < 2 && commit == _sha)
            throw NoPass(found);
        if (parents.Count != 2)
            throw NoPass([.. found, $"{Short(commit)} is not a sync, so a PASS on an earlier commit does not cover it; it needs a new Review"]);
        if (!_commits.Contains(_pin, parents[1]))
            throw NoPass([.. found, $"{Short(commit)} merges {Short(parents[1])}, which {target} does not contain, so it is not a sync; it needs a new Review"]);
        if (_commits.Merge(parents[0], parents[1]).Tree != tree)
            throw NoPass([.. found, $"{Short(commit)} is a hand-shaped sync: its tree is not git's automatic merge of its parents; it needs a new Review"]);
        return parents[0];
    }

    private MergeStop NoPass(IEnumerable<string> details) =>
        MergeStop.Refused($"PR #{_number}'s Independent review holds no PASS for candidate {Short(_sha)}", details);

    // The verdict lives on the Review ticket (4.0.0 spec R17); the PR's line only points at it. The ticket cannot
    // show who wrote it, since agents share one Linear user, so independence stays its officer's to keep. A FAIL there for a
    // sync after the passed commit, the last of these, refuses like one in the PR's section.
    private string TicketVerdict(ReviewVerdict pass, List<string> judged)
    {
        var commit = judged[^1];
        var key = pass.Reviews is [var named] ? named : throw MergeStop.Refused($"the PASS for {Short(commit)} does not name one Review ticket; "
            + "its line ends with '; review <Review ticket link>', the finished Review that holds the verdict");
        var ticket = _reviews.Read(key);
        if (ticket.Deleted)
            throw MergeStop.Refused($"Review {key} is deleted");
        if (!ticket.IsReview)
            throw MergeStop.Refused($"{key} is not a Review ticket: it lacks the label Review of the group Type");
        if (!ticket.Done)
            throw MergeStop.Refused($"Review {key} is {ticket.State}, not Done");

        var verdicts = ticket.Comments.SelectMany(comment => IndependentReview.OfComment(comment.Body).Select(verdict => (Verdict: verdict, comment.Url))).ToList();
        if (judged.Find(one => verdicts.Any(entry => !entry.Verdict.Pass && Names(entry.Verdict.Candidate, one))) is { } failed)
            throw MergeStop.Refused($"Review {key} also holds a FAIL for {Short(failed)}");
        var passes = verdicts.Where(entry => entry.Verdict.Pass && Names(entry.Verdict.Candidate, commit)).ToList();
        if (passes.Count == 0)
            throw MergeStop.Refused($"Review {key} holds no PASS for {Short(commit)}", verdicts.Where(entry => entry.Verdict is { Pass: true, Candidate: not null })
                .Select(entry => $"found PASS for {Short(entry.Verdict.Candidate!)}").Distinct());
        var match = passes.FirstOrDefault(entry => entry.Verdict.Rubric == pass.Rubric && SameBase(entry.Verdict.Base, pass.Base)
            && (entry.Verdict.Reviews == null || entry.Verdict.Reviews is [var own] && (own == key || own == ticket.Key)));
        return match.Verdict == null
            ? throw MergeStop.Refused($"Review {key}'s PASS for {Short(commit)} differs from the PR's: the Review says {Terms(passes[0].Verdict)}, "
                + $"the PR says {Terms(pass)}; the PR's line repeats the Review's own, ending with '; review <Review ticket link>'")
            : $"{key} {match.Url}";
    }

    private static string Terms(ReviewVerdict verdict) => $"rubric {verdict.Rubric}, base {(verdict.Base == null ? "none" : Short(verdict.Base))}"
        + verdict.Reviews switch { null => "", [] => ", review unclear", var keys => $", review {string.Join(" and ", keys)}" };

    private static bool SameBase(string? left, string? right) => left == null || right == null
        ? left == right
        : left.StartsWith(right, StringComparison.Ordinal) || right.StartsWith(left, StringComparison.Ordinal);

    private void CheckReviewedBase(ReviewVerdict pass, string commit, string target)
    {
        var master = !FeatureBranch.IsValid(target, _checkout.Root);
        if (master && (pass.Base == null || !FullShaRegex().IsMatch(pass.Base)))
            throw MergeStop.Refused($"the PASS for {Short(commit)} names no base by its full SHA, and a merge into {target} needs the one it was reviewed against");
        if (pass.Base == null)
            Console.WriteLine($"note: the PASS for {Short(commit)} names no base; the base check is skipped");
        // GitHub named the pin itself, so a 404 here means that it does not know the reviewed base, or that the two share no history:
        // either way the target does not contain it.
        else if (Contains(_pin, pass.Base) != true)
            throw MergeStop.Refused($"the PASS for {Short(commit)} reviewed against {Short(pass.Base)}, which {target} does not contain");
        else if (master)
            CheckReviewSaw(pass.Base, commit, target);
    }

    // A full SHA must be the commit; an abbreviated one counts only when GitHub resolves it to exactly the
    // commit, and an ambiguous prefix (422) resolves to nothing.
    private bool Names(string? candidate, string commit)
    {
        if (candidate == null || !commit.StartsWith(candidate, StringComparison.Ordinal))
            return false;
        if (candidate.Length == commit.Length)
            return true;
        var reply = _github.Send("GET", $"{_repo}/commits/{candidate}");
        var what = $"could not resolve candidate {candidate}";
        return reply.Status is not (404 or 422)
            && (Text(Expect(reply, 200, what), "sha") is { Length: > 0 } sha ? sha == commit : throw MergeStop.ToolError($"{what}: GitHub's answer names no commit"));
    }
}
