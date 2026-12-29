namespace DynaDocs.Services.Merge;

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DynaDocs.Utils;
using static CommitSha;
using static GitHubJson;

/// <summary>
/// <c>dydo merge</c>: merge a reviewed PR into its base, a <c>feature/*</c> branch or the default branch, with a merge commit, or refuse.
/// In order: the repository is origin's; a SHA the base holds already is success only by the merge
/// this command makes, so a rerun after a lost answer is safe, and exits 2 by anything else; the base is a feature branch, or the
/// default branch for a two-way PR that meets that route's own rules too; the head is the pinned SHA; the base's tip, read from the branch ref and never from the
/// PR's <c>base.sha</c>, is the pin; no work the target reverted is left out unsaid; the PR body holds that SHA's PASS, or an ancestor's when only clean syncs
/// follow it, and the finished Review ticket it names holds the same one; the two combine cleanly, and
/// git's automatic merge of them is the tree that lands; its checks are green; and DYTEST holds a green for that tree
/// when the PR changes source its profile lists (<see cref="DytestGreen"/>). The merge
/// names the validated base and the SHA, so a retarget or a push after the checks cannot change where or
/// what lands. The pin only refuses: it never names the target, and it reaches a write only as the
/// merge's first parent and as the value the ref must still hold for the move, equal to the tip just
/// read. Nothing writes before every check has passed, and a dry run writes nothing.
/// </summary>
internal sealed partial class PullRequestMerge
{
    private static readonly HashSet<string> DefaultBranchNames = new(["master", "main"], StringComparer.OrdinalIgnoreCase);
    private const string Bases = "dydo merge merges only into feature/* branches and, for a two-way PR, into the default branch when it is named master or main";

    private static readonly HashSet<string> Relations = ["ahead", "behind", "identical", "diverged"];

    // The pauses before each reread when GitHub's reads lag behind a merge: three rereads after the first, four seconds in all.
    private static readonly TimeSpan[] RereadPauses = [TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)];

    private readonly MergeCheckout _checkout;
    private readonly IGitHubApi _github;
    private readonly ICommitGraph _commits;
    private readonly IReviewTickets _reviews;
    private readonly Func<string, IReadOnlyList<string>, DytestReply?> _dytest;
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
        _reviews = sources.Reviews();
        _dytest = sources.Dytest;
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
            var sha = Pin(request.Head, "--match-head-commit takes the full 40-character SHA of the PR head, the commit the reviewer passed or a later one that adds only clean syncs");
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
        var defaultBranch = ReadDefaultBranch();
        if (!pull.Closed)
            CheckPull(pull, defaultBranch);
        else if (!IsMaster(pull.Base, defaultBranch) && !IsFeatureBase(pull.Base, defaultBranch))
            throw Closed();
        // What the branch holds comes before the pin, the head and every other check: GitHub can still show a landed PR as open.
        if (pull.Merged)
            return VouchFor(pull);
        var branch = ReadBranch(pull.Base) ?? throw (pull.Closed ? Closed() : Moved(pull.Base));
        var tip = TipOf(branch, pull.Base);
        var held = Contains(tip, _sha);
        if (held == true)
            return VouchFor(pull);
        // GitHub knows the PR's head. Another SHA it may never have seen: that one is refused below, as not the head.
        if (held == null && pull.HeadSha == _sha)
            throw NotCompared(_sha, tip);
        if (pull.Closed)
            throw Closed();
        if (pull.HeadSha != _sha)
            throw MergeStop.Refused($"PR #{_number} head is {Short(pull.HeadSha)}, not the pinned {Short(_sha)}; "
                + $"if only clean syncs follow the reviewed commit, rerun with --match-head-commit {pull.HeadSha}; any other commit needs a Review of the head");
        if (tip != _pin)
            throw OffThePin(pull.Base, tip);
        var master = IsMaster(pull.Base, defaultBranch);
        RevertedLanding.Refuse(_commits, pull.Base, pull.HeadRef, master && GathersPrs(pull), _pin, _sha);
        if (master)
            CheckMasterRoute(pull, branch);
        var review = ApprovedReview(pull);
        var tree = CombinedTree.Of(_commits, pull.Base, _pin, _sha);
        if (CommitChecks.Refusal(_github, _repo, _sha, pull.Base, branch, out var ignored) is { } checks)
            throw MergeStop.Refused(checks);
        foreach (var suite in ignored)
            Console.WriteLine($"note: ignored {suite}");
        Console.WriteLine($"note: {new DytestGreen(_commits, arguments => _dytest(_checkout.Root, arguments), _pin, _sha, tree).Check()}");
        if (master)
        {
            CheckUnchanged(pull);
            SayWhatWasNotChecked(pull);
        }

        if (dryRun)
        {
            Console.WriteLine($"would merge {Short(_sha)} into {pull.Base} at {Short(_pin)} (PR #{_number})");
            return ExitCodes.Success;
        }

        var message = CommitMessage(pull, review);
        var merge = master || RelationOfTheHead() == "ahead" ? WriteTwoParentMerge(pull.Base, tree, message) : PostMerge(pull.Base, message);
        if (merge == null)
            return VouchFor(pull);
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
        var what = $"could not read PR #{_number} from {_checkout.Origin}";
        var pull = reply.Status == 404 ? null : PullRequest.From(Expect(reply, 200, what), what);
        return pull != null && string.Equals(pull.BaseRepo, _checkout.Origin.FullName, StringComparison.OrdinalIgnoreCase)
            ? pull
            : throw MergeStop.Refused($"PR #{_number} is not a pull request in {_checkout.Origin}");
    }

    private string ReadDefaultBranch()
    {
        var reply = _github.Send("GET", _repo);
        if (reply.Status == 200 && Text(reply.Json, "default_branch") is { Length: > 0 } name)
            return name;
        var why = reply.Status == 0 ? $": {reply.Error}" : "";
        throw MergeStop.Refused($"could not read {_checkout.Origin.FullName}'s default branch from GitHub; this run merged nothing{why}");
    }

    private void CheckPull(PullRequest pull, string defaultBranch)
    {
        if (pull.Draft)
            throw MergeStop.Refused($"PR #{_number} is a draft");
        if (pull.HeadRepo == null || !string.Equals(pull.HeadRepo, pull.BaseRepo, StringComparison.OrdinalIgnoreCase))
            throw MergeStop.Refused($"PR #{_number} comes from {pull.HeadRepo ?? pull.HeadLabel}; dydo merge merges same-repository PRs only");
        if (IsMaster(pull.Base, defaultBranch))
            CheckDoor(pull);
        else if (DefaultNamed(pull.Base, defaultBranch) is { } named)
            throw MergeStop.Refused($"{pull.Base} is this repository's default branch ({named}); {Bases}");
        else if (DefaultBranchNames.Contains(pull.Base))
            throw MergeStop.Refused($"{pull.Base} is a default branch name (this repository's default is {defaultBranch}); {Bases}");
        else if (!FeatureBranch.IsValid(pull.Base, _checkout.Root))
            throw MergeStop.Refused($"PR #{_number} targets {pull.Base}; {Bases}");
    }

    private bool IsFeatureBase(string name, string defaultBranch) =>
        DefaultNamed(name, defaultBranch) == null && FeatureBranch.IsValid(name, _checkout.Root);

    // GitHub's default read fresh, or the local origin/HEAD's name: either refuses, whatever its case.
    private string? DefaultNamed(string name, string defaultBranch) =>
        new[] { defaultBranch, _checkout.OriginHead }.FirstOrDefault(named => string.Equals(named, name, StringComparison.OrdinalIgnoreCase));

    // The tip comes from the branch ref: a PR's base.sha can be stale long after the branch advanced.
    private MergeStop Closed() => MergeStop.Refused($"PR #{_number} is closed");

    private MergeStop OffThePin(string name, string tip) =>
        MergeStop.Refused($"{name} is at {Short(tip)}, not the pinned {Short(_pin)}; nothing merged - re-pin the target and re-contract");

    private static string TipOf(JsonNode branch, string name) =>
        Text(branch, "commit", "sha") is { } tip && FullShaRegex().IsMatch(tip) ? tip : throw MergeStop.ToolError($"GitHub named no tip for {name}");

    private JsonNode? ReadBranch(string name)
    {
        var reply = _github.Send("GET", $"{_repo}/branches/{name}");
        return reply.Status == 404 ? null : Expect(reply, 200, $"could not read {name}");
    }

    // Null when GitHub cannot say: an unknown is never a no, neither before the write nor after it.
    private bool? Contains(string tip, string commit) => Compare(commit, tip) is { } relation ? relation is "ahead" or "identical" : null;

    // GitHub's own merge would fast-forward a head that is ahead, so how the two relate has to be known before the write.
    private string RelationOfTheHead() => Compare(_pin, _sha) ?? throw NotCompared(_pin, _sha);

    private static MergeStop NotCompared(string baseRef, string head) =>
        MergeStop.ToolError($"could not compare {Short(baseRef)} with {Short(head)}: GitHub does not know both or finds no history they share (HTTP 404); this run merged nothing");

    // How head relates to base: ahead, behind, identical or diverged; null when GitHub answers 404.
    private string? Compare(string baseRef, string head)
    {
        var reply = _github.Send("GET", $"{_repo}/compare/{baseRef}...{head}?per_page=1");
        var what = $"could not compare {Short(baseRef)} with {Short(head)}";
        if (reply.Status == 404)
            return null;
        return Text(Expect(reply, 200, what), "status") is { } status && Relations.Contains(status)
            ? status
            : throw MergeStop.ToolError($"{what}: GitHub's answer names no status");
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

    private string CommitMessage(PullRequest pull, Approval review) =>
        $"{Subject(pull)}\n\n{pull.Title}\n\n"
        + $"Dydo-Merge: dydo {DydoVersion.Build}\nReviewed-Candidate: {review.Commit}\nTarget-Tip: {_pin}\n"
        + string.Join("\n", review.Verdicts.Select(verdict => $"Review: {verdict}"));

    private string Subject(PullRequest pull) => $"Merge pull request #{_number} from {_checkout.Origin.Owner}/{pull.HeadRef}";

    private MergeStop Moved(string target) =>
        MergeStop.Refused($"{target} moved or no longer exists on {_checkout.Origin.FullName}; nothing merged - rerun");

    private static JsonNode? Expect(GitHubReply reply, int status, string what) =>
        reply.Status == status ? reply.Json : throw Failed(what, reply);

    private static MergeStop Failed(string what, GitHubReply reply) =>
        MergeStop.ToolError($"{what}: {reply.Reason}");

    [GeneratedRegex(@"\A[0-9a-f]{40}\z")]
    private static partial Regex FullShaRegex();

    private sealed record PullRequest(
        bool Closed, bool Merged, bool Draft, string Title, string Body, string Base, string? BaseRepo,
        string HeadSha, string HeadRef, string? HeadRepo, string HeadLabel)
    {
        /// <exception cref="MergeStop">A field that decides is missing: read as no, it would let a closed or a draft PR through.</exception>
        public static PullRequest From(JsonNode? pull, string what) => new(
            Text(pull, "state") switch { "closed" => true, "open" => false, _ => throw Unread(what, "state") },
            YesNo(pull, "merged") ?? throw Unread(what, "merged"), YesNo(pull, "draft") ?? throw Unread(what, "draft"), Text(pull, "title") ?? "", Text(pull, "body") ?? "",
            Text(pull, "base", "ref") ?? "", Text(pull, "base", "repo", "full_name"),
            Text(pull, "head", "sha") ?? "", Text(pull, "head", "ref") is { Length: > 0 } branch ? branch : throw Unread(what, "head branch"), Text(pull, "head", "repo", "full_name"),
            Text(pull, "head", "label") ?? "a deleted fork");

        private static MergeStop Unread(string what, string field) => MergeStop.ToolError($"{what}: GitHub's answer has no readable {field}");
    }
}
