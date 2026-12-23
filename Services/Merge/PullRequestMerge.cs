namespace DynaDocs.Services.Merge;

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DynaDocs.Utils;
using static CommitSha;
using static GitHubJson;

/// <summary>
/// <c>dydo merge</c>: merge a reviewed PR into its <c>feature/*</c> base with a merge commit, or refuse.
/// In order: the repository is origin's; a closed PR is reconciled first (its SHA already in a feature
/// base, by a merge that keeps the pins, is success, so a rerun after a lost answer is safe); the base is a feature branch and not the
/// default; the head is the reviewed SHA; the base's tip, read from the branch ref and never from the
/// PR's <c>base.sha</c>, is the pin; the PR body holds that SHA's PASS; the two combine cleanly, and git's
/// automatic merge of them is the tree that lands; its checks are green. The merge
/// names the validated base and the SHA, so a retarget or a push after the checks cannot change where or
/// what lands. The pin only refuses: it never names the target, and it reaches a write only as the
/// merge's first parent and as the value the ref must still hold for the move, equal to the tip just
/// read. Nothing writes before every check has passed, and a dry run writes nothing.
/// </summary>
internal sealed partial class PullRequestMerge
{
    private static readonly HashSet<string> MergeRubrics = ["code", "docs", "merge"];

    private static readonly HashSet<string> DefaultBranchNames = new(["master", "main"], StringComparer.OrdinalIgnoreCase);
    private const string MainRoute = "dydo merge does not merge into it: a one-way change lands there by the user's click, "
        + "and a two-way change's AFK route is not built yet";

    // The pauses before each reread when GitHub's reads lag behind a merge: three rereads after the first, four seconds in all.
    private static readonly TimeSpan[] RereadPauses = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)];

    private readonly MergeCheckout _checkout;
    private readonly IGitHubApi _github;
    private readonly ICommitGraph _commits;
    private readonly int _number;
    private readonly string _sha;
    private readonly string _pin;
    private readonly string _repo;
    private readonly Action<TimeSpan> _wait;

    private PullRequestMerge(MergeCheckout checkout, MergeSources sources, int number, string sha, string pin)
    {
        _checkout = checkout;
        _github = sources.GitHub(checkout.Origin.Host);
        _commits = sources.Commits(checkout.Root);
        _wait = sources.Wait;
        _number = number;
        _sha = sha;
        _pin = pin;
        _repo = checkout.Origin.ApiPath;
    }

    public static int Run(string currentDirectory, MergeRequest request, MergeSources sources)
    {
        try
        {
            var sha = Pin(request.Head, "--match-head-commit takes the full 40-character SHA the reviewer passed");
            var pin = Pin(request.Target, "--match-base-commit takes the full 40-character SHA of the target branch tip you pinned");
            return new PullRequestMerge(MergeCheckout.Locate(currentDirectory), sources, request.Number, sha, pin).Merge(request.DryRun);
        }
        catch (MergeStop stop)
        {
            foreach (var line in stop.Lines)
                Console.Error.WriteLine(line);
            return stop.ExitCode;
        }
    }

    private static string Pin(string? given, string takes) =>
        given?.ToLowerInvariant() is { } pin && FullShaRegex().IsMatch(pin) ? pin : throw MergeStop.Refused(takes);

    private int Merge(bool dryRun)
    {
        var pull = ReadPull();
        if (pull.Closed)
            return Reconcile(pull);

        var defaultBranch = ReadDefaultBranch();
        CheckPull(pull, defaultBranch);
        // GitHub can show a landed PR as open for a while, so what the branch holds comes before the pin and every other check.
        var branch = ReadBranch(pull.Base) ?? throw Moved(pull.Base);
        if (Integrated(pull, TipOf(branch, pull.Base)))
            return ExitCodes.Success;
        AtThePin(branch, pull.Base);
        var pass = ReviewPass(pull, _pin);
        // DYD-3496 asks DYTEST here for a green receipt keyed by this tree (4.0.0 spec R23); nothing checks one yet.
        var tree = CombinedTree.Of(_commits, pull.Base, _pin, _sha);
        if (CommitChecks.Refusal(_github, _repo, _sha, pull.Base, branch, out var ignored) is { } checks)
            throw MergeStop.Refused(checks);
        foreach (var suite in ignored)
            Console.WriteLine($"note: ignored {suite}");

        if (dryRun)
        {
            Console.WriteLine($"would merge {Short(_sha)} into {pull.Base} at {Short(_pin)} (PR #{_number})");
            return ExitCodes.Success;
        }

        var message = CommitMessage(pull, pass);
        var merge = Compare(_pin, _sha) == "ahead" ? WriteTwoParentMerge(pull.Base, tree, message) : PostMerge(pull.Base, message);
        if (merge == null)
            return Merged(pull);
        CheckLanded(pull.Base, merge, tree);
        Report(pull, merge, defaultBranch);
        return ExitCodes.Success;
    }

    private PullRequest ReadPull()
    {
        var reply = _github.Send("GET", $"{_repo}/pulls/{_number}");
        if (reply.Status == 0 && _checkout.Origin.IsSsh)
            throw MergeStop.ToolError($"could not read PR #{_number} from {_checkout.Origin}: {reply.Error}; "
                + $"if {_checkout.Origin.Host} is an SSH alias, {_checkout.Origin.RealHostHint}");
        var pull = reply.Status == 404 ? null : PullRequest.From(Expect(reply, 200, $"could not read PR #{_number} from {_checkout.Origin}"));
        return pull != null && string.Equals(pull.BaseRepo, _checkout.Origin.FullName, StringComparison.OrdinalIgnoreCase)
            ? pull
            : throw MergeStop.Refused($"PR #{_number} is not a pull request in {_checkout.Origin}");
    }

    private int Reconcile(PullRequest pull)
    {
        var feature = IsFeatureBase(pull.Base, ReadDefaultBranch());
        if (feature && pull.Merged)
            return Merged(pull);
        var tip = feature ? Text(ReadBranch(pull.Base), "commit", "sha") : null;
        return tip != null && Integrated(pull, tip) ? ExitCodes.Success : throw MergeStop.Refused($"PR #{_number} is closed");
    }

    private string ReadDefaultBranch()
    {
        var reply = _github.Send("GET", _repo);
        return reply.Status == 200 && Text(reply.Json, "default_branch") is { Length: > 0 } name
            ? name
            : throw MergeStop.Refused($"could not read {_checkout.Origin.FullName}'s default branch from GitHub; nothing merged");
    }

    private void CheckPull(PullRequest pull, string defaultBranch)
    {
        if (pull.Draft)
            throw MergeStop.Refused($"PR #{_number} is a draft");
        if (pull.HeadRepo == null || !string.Equals(pull.HeadRepo, pull.BaseRepo, StringComparison.OrdinalIgnoreCase))
            throw MergeStop.Refused($"PR #{_number} comes from {pull.HeadRepo ?? pull.HeadLabel}; dydo merge merges same-repository PRs only");
        if (DefaultNamed(pull.Base, defaultBranch) is { } named)
            throw MergeStop.Refused($"{pull.Base} is this repository's default branch ({named}); {MainRoute}");
        if (DefaultBranchNames.Contains(pull.Base))
            throw MergeStop.Refused($"{pull.Base} is a default branch name (this repository's default is {defaultBranch}); "
                + MainRoute);
        if (!FeatureBranch.IsValid(pull.Base, _checkout.Root))
            throw MergeStop.Refused($"PR #{_number} targets {pull.Base}; dydo merge merges only into feature/* branches - "
                + "into master, main or the default branch a one-way change lands by the user's click, "
                + "and a two-way change's AFK route is not built yet");
        if (pull.HeadSha != _sha)
            throw MergeStop.Refused($"PR #{_number} head is {Short(pull.HeadSha)}, not the reviewed {Short(_sha)}; "
                + $"review {Short(pull.HeadSha)} or merge what was reviewed");
    }

    private bool IsFeatureBase(string name, string defaultBranch) =>
        DefaultNamed(name, defaultBranch) == null && FeatureBranch.IsValid(name, _checkout.Root);

    // GitHub's default read fresh, or the local origin/HEAD's name: either refuses, whatever its case.
    private string? DefaultNamed(string name, string defaultBranch) =>
        new[] { defaultBranch, _checkout.OriginHead }.FirstOrDefault(named => string.Equals(named, name, StringComparison.OrdinalIgnoreCase));

    private ReviewVerdict ReviewPass(PullRequest pull, string tip)
    {
        var verdicts = IndependentReview.Parse(pull.Body);
        var passes = verdicts.Where(verdict => verdict.Pass && Names(verdict.Candidate)).ToList();
        if (passes.Count == 0)
            throw MergeStop.Refused($"PR #{_number}'s Independent review holds no PASS for candidate {Short(_sha)}",
                verdicts.Where(verdict => verdict is { Pass: true, Candidate: not null })
                    .Select(verdict => $"found PASS for {Short(verdict.Candidate!)}").Distinct());
        if (verdicts.Any(verdict => !verdict.Pass && Names(verdict.Candidate)))
            throw MergeStop.Refused($"the review section also holds a FAIL for {Short(_sha)}");

        var pass = passes.FirstOrDefault(verdict => MergeRubrics.Contains(verdict.Rubric))
            ?? throw MergeStop.Refused($"the PASS for {Short(_sha)} is a {passes[0].Rubric} review; a merge needs a code, docs or merge PASS");
        if (pass.Base == null)
            Console.WriteLine($"note: the PASS for {Short(_sha)} names no base; the base check is skipped");
        else if (!Contains(tip, pass.Base))
            throw MergeStop.Refused($"the PASS for {Short(_sha)} reviewed against {Short(pass.Base)}, which {pull.Base} does not contain");
        return pass;
    }

    // A full SHA must be the SHA; an abbreviated one counts only when GitHub resolves it to exactly the
    // SHA, and an ambiguous prefix (422) resolves to nothing.
    private bool Names(string? candidate)
    {
        if (candidate == null || !_sha.StartsWith(candidate, StringComparison.Ordinal))
            return false;
        if (candidate.Length == _sha.Length)
            return true;
        var reply = _github.Send("GET", $"{_repo}/commits/{candidate}");
        return reply.Status is not (404 or 422) && Text(Expect(reply, 200, $"could not resolve candidate {candidate}"), "sha") == _sha;
    }

    // The tip comes from the branch ref: a PR's base.sha can be stale long after the branch advanced.
    private void AtThePin(JsonNode branch, string name)
    {
        var tip = TipOf(branch, name);
        if (tip != _pin)
            throw MergeStop.Refused($"{name} is at {Short(tip)}, not the pinned {Short(_pin)}; nothing merged - re-pin the target and re-contract");
    }

    private static string TipOf(JsonNode branch, string name) =>
        Text(branch, "commit", "sha") ?? throw MergeStop.ToolError($"GitHub named no tip for {name}");

    private JsonNode? ReadBranch(string name)
    {
        var reply = _github.Send("GET", $"{_repo}/branches/{name}");
        return reply.Status == 404 ? null : Expect(reply, 200, $"could not read {name}");
    }

    private bool Contains(string tip, string commit) => Compare(commit, tip) is "ahead" or "identical";

    // How head relates to base: ahead, behind, identical or diverged; null when either is unknown.
    private string? Compare(string baseRef, string head)
    {
        var reply = _github.Send("GET", $"{_repo}/compare/{baseRef}...{head}?per_page=1");
        return reply.Status == 404 ? null : Text(Expect(reply, 200, $"could not compare {Short(baseRef)} with {Short(head)}"), "status");
    }

    private void Report(PullRequest pull, string merge, string defaultBranch)
    {
        Console.WriteLine($"merged PR #{_number} ({Short(_sha)}) into {pull.Base} at {Short(_pin)} as {Short(merge)}; PR marked merged: {MarkedMerged()}");

        var now = _github.Send("GET", _repo);
        if (now.Status == 200 && Text(now.Json, "default_branch") is { Length: > 0 } current && current != defaultBranch)
            Console.WriteLine($"warning: {_checkout.Origin.FullName}'s default branch changed during the run, from {defaultBranch} to {current}");
    }

    // GitHub marks a PR merged asynchronously, so a good write can still read merged:false at first. Each
    // answer decides: true is yes, a failed read is unverified, and false is read again after a pause until
    // the pauses run out, then pending. It only reads, and never reports no after a successful write.
    private string MarkedMerged()
    {
        for (var attempt = 0; ; attempt++)
        {
            var reread = _github.Send("GET", $"{_repo}/pulls/{_number}");
            if (reread.Status != 200)
                return "unverified";
            if (Flag(reread.Json, "merged"))
                return "yes";
            if (attempt == RereadPauses.Length)
                return "pending";
            _wait(RereadPauses[attempt]);
        }
    }

    private string CommitMessage(PullRequest pull, ReviewVerdict pass) =>
        $"Merge pull request #{_number} from {_checkout.Origin.Owner}/{pull.HeadRef}\n\n{pull.Title}\n\n"
        + $"Dydo-Merge: dydo {DydoVersion.Build}\nReviewed-Candidate: {_sha}\nTarget-Tip: {_pin}\nReview: {(pass.Line.Length > 200 ? pass.Line[..200] : pass.Line)}";

    private MergeStop Moved(string target) =>
        MergeStop.Refused($"{target} moved or no longer exists on {_checkout.Origin.FullName}; nothing merged - rerun");

    private static JsonNode? Expect(GitHubReply reply, int status, string what) =>
        reply.Status == status ? reply.Json : throw Failed(what, reply);

    private static MergeStop Failed(string what, GitHubReply reply) =>
        MergeStop.ToolError(reply.Status == 0 ? $"{what}: {reply.Error}" : $"{what}: {reply.Message} (HTTP {reply.Status})");

    [GeneratedRegex(@"\A[0-9a-f]{40}\z")]
    private static partial Regex FullShaRegex();

    private sealed record PullRequest(
        bool Closed, bool Merged, bool Draft, string Title, string Body, string Base, string? BaseRepo,
        string HeadSha, string HeadRef, string? HeadRepo, string HeadLabel)
    {
        public static PullRequest From(JsonNode? pull) => new(
            Text(pull, "state") == "closed", Flag(pull, "merged"), Flag(pull, "draft"), Text(pull, "title") ?? "", Text(pull, "body") ?? "",
            Text(pull, "base", "ref") ?? "", Text(pull, "base", "repo", "full_name"),
            Text(pull, "head", "sha") ?? "", Text(pull, "head", "ref") ?? "", Text(pull, "head", "repo", "full_name"),
            Text(pull, "head", "label") ?? "a deleted fork");
    }
}
