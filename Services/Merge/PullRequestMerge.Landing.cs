namespace DynaDocs.Services.Merge;

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DynaDocs.Utils;
using static CommitSha;
using static GitHubJson;

/// <summary>The writes of <c>dydo merge</c>, and the check of what they landed.</summary>
internal sealed partial class PullRequestMerge
{
    private const string MayHaveLanded = "may have landed - rerun, which says whether it did";
    private const string CompareWhatLanded = "compare what landed with the reviewed head and get a Review of any difference";

    // GitHub cannot make POST /merges conditional on a tip: the ref is read again just before it, and
    // CheckLanded reads the merge's first parent after it; a move in between still lands, and says so.
    /// <summary>The merge commit's SHA, or null when the SHA is in the base already.</summary>
    private string? PostMerge(string target, string message)
    {
        var tip = TipOf(ReadBranch(target) ?? throw Moved(target), target);
        if (tip != _pin)
            return Contains(tip, _sha) switch { true => null, false => throw OffThePin(target, tip), null => throw NotCompared(_sha, tip) };
        var reply = _github.Send("POST", $"{_repo}/merges",
            new JsonObject { ["base"] = target, ["head"] = _sha, ["commit_message"] = message });
        return reply.Status switch
        {
            201 => Text(reply.Json, "sha") ?? throw MergeStop.ToolError($"GitHub merged PR #{_number} but named no merge commit"),
            204 => null,
            409 => throw MergeStop.Refused($"{Short(_sha)} conflicts with {target}; the change's own captain resolves it on its branch, and the resolution gets a new Review"),
            404 => throw Moved(target),
            _ when IsRefusal(reply) => throw Failed($"GitHub refused the merge of PR #{_number}", reply),
            _ => throw Failed($"GitHub gave no clear answer to the merge of PR #{_number}", reply).And($"it {MayHaveLanded}")
        };
    }

    // On no answer, a server's error or an answer nobody knows, GitHub may have done what was asked before it failed to say so.
    private static bool IsRefusal(GitHubReply reply) => reply.Status is >= 400 and < 500;

    // What this run landed is checked against what was approved: the pin and the head as its only parents, in that
    // order, and the tree git gives for them. A difference is a merge that landed, never a refusal to retry.
    private void CheckLanded(string target, string merge, string tree)
    {
        const string review = "the merge landed and its actual parents need merge review";
        var landed = $"PR #{_number} merged into {target} as {Short(merge)}, but its";
        var commit = Expect(_github.Send("GET", $"{_repo}/git/commits/{merge}"), 200, $"{landed} parents could not be read; {review}");
        var parents = Items(commit, "parents").Select(parent => Text(parent, "sha") ?? "unnamed").ToList();
        var (first, second) = (parents.ElementAtOrDefault(0) ?? "unnamed", parents.ElementAtOrDefault(1) ?? "unnamed");
        if (first != _pin)
            throw MergeStop.ToolError($"{landed} first parent is {Short(first)}, not the pinned {Short(_pin)}; {review}");
        if (second != _sha)
            throw MergeStop.ToolError($"{landed} second parent is {second}, not the reviewed head {_sha}; {review}");
        if (parents.Count > 2)
            throw MergeStop.ToolError($"{landed} parents number {parents.Count}, not two; {review}");
        var actual = Text(commit, "tree", "sha") ?? "unnamed";
        if (actual != tree)
            throw MergeStop.ToolError($"{landed} tree is {actual}, not {tree}, git's automatic merge of its parents; "
                + "the merge landed and its actual tree needs merge review");
    }

    // The target holds the SHA already, or GitHub says the PR is merged. GitHub's reads can lag behind its answers, so the
    // branch is read again after each pause.
    private int VouchFor(PullRequest pull)
    {
        for (var attempt = 0; ; attempt++)
        {
            var tip = ReadBranch(pull.Base) is { } branch ? TipOf(branch, pull.Base) : null;
            var held = tip == null ? false : Contains(tip, _sha);
            if (tip != null && held == true)
                return JudgeEntry(pull, tip);
            if (attempt == RereadPauses.Length)
                throw NotShown(pull, tip, held);
            _wait(RereadPauses[attempt]);
        }
    }

    // GitHub says the PR is merged or its head is in, and no read showed that. Held is null when GitHub could not compare the two.
    private MergeStop NotShown(PullRequest pull, string? tip, bool? held)
    {
        var said = (pull.Merged ? $"GitHub says PR #{_number} is merged" : $"GitHub answered a moment ago that {pull.Base} already holds PR #{_number}") + ", but";
        var rerun = $"rerun in a minute, and if that says the same, {CompareWhatLanded}";
        if (tip == null)
            return MergeStop.ToolError($"{said} {pull.Base} is gone; this run merged nothing; {rerun}");
        return held == null
            ? MergeStop.ToolError($"{said} could not compare its reviewed head {Short(_sha)} with {pull.Base} at {Short(tip)} (HTTP 404), so whether it landed is unknown; {rerun}")
            : MergeStop.ToolError($"{said} {pull.Base} at {Short(tip)} does not hold its reviewed head {Short(_sha)}; this run merged nothing; {rerun}");
    }

    // This run did not land the head, so it says success only for a merge this command made, and otherwise names what the head
    // came in through and leaves the judgement to a person.
    private int JudgeEntry(PullRequest pull, string tip)
    {
        _commits.Require(tip, _sha);
        var entry = _commits.EntryOf(tip, _sha);
        var holds = $"{pull.Base} already holds {Short(_sha)}, the reviewed head of PR #{_number},";
        if (LaterHead(pull, entry) is { } later)
            throw MergeStop.ToolError($"{holds} through merge {Short(entry!.Sha)} of a later head of this PR, {Short(later)}; this run merged nothing; "
                + $"rerun with --match-head-commit {later}, which says how that head landed");
        if (Departure(pull, entry) is { } departure)
            throw MergeStop.ToolError($"{holds} {departure}; this run merged nothing; "
                + $"if that was intended, {(pull.Closed ? "there is nothing left to merge" : $"close PR #{_number} by hand")}; otherwise {CompareWhatLanded}");
        Console.WriteLine($"already integrated (no new merge commit): PR #{_number} ({Short(_sha)}) is in {pull.Base}");
        return ExitCodes.Success;
    }

    // The PR's own head after the pinned one, when that is what landed: GitHub names it as the PR's head, or the merge names the PR.
    private string? LaterHead(PullRequest pull, LoggedCommit? entry) =>
        entry is { Parents: [_, var second] } && second != _sha && (second == pull.HeadSha || entry.Subject == Subject(pull)) ? second : null;

    // How the commit the head came in through differs from the merge this command makes; null when it is that merge. The last
    // Target-Tip line is the one this command writes, below the PR's title, and names the tip it was approved on. Without one
    // nobody approved the merge on its first parent, however good its files are.
    private string? Departure(PullRequest pull, LoggedCommit? entry)
    {
        if (entry is not { Parents.Count: >= 2 })
            return "without a merge";
        var through = $"through merge {Short(entry.Sha)}";
        if (entry.Parents.Count > 2)
            return $"{through}, which has {entry.Parents.Count} parents";
        // Someone's stale copy of the target pulled the target in, so this command's merge now sits behind the pull's second parent.
        if (entry.Parents[1] != _sha && _commits.EntryOf(entry.Parents[1], _sha) is { } inner && inner.Subject == Subject(pull) && Departure(pull, inner) == null)
            return $"{through} of {pull.Base}'s own history, which holds dydo merge's merge {Short(inner.Sha)} of this PR, as after a git pull into a local branch that was behind";
        if (entry.Parents[1] != _sha)
            return $"{through} of another head, {Short(entry.Parents[1])}, as when a PR stacked on this one lands first";
        var first = entry.Parents[0];
        if (TargetTipRegex().Matches(entry.Message).LastOrDefault() is not { } trailer)
            return $"{through}, which dydo merge did not make";
        if (trailer.Groups["pin"].Value != first)
            return $"{through}, which was made for another tip";
        return _commits.Merge(first, _sha).Tree == _commits.Read(entry.Sha).Tree ? null : $"{through}, whose files are not git's automatic merge";
    }

    [GeneratedRegex(@"^Target-Tip: (?<pin>[0-9a-f]{40})$", RegexOptions.Multiline)]
    private static partial Regex TargetTipRegex();

    // The base tip is an ancestor of the SHA, so GitHub would fast-forward and leave no merge commit:
    // write the two-parent commit on the pin, with the tree git gives for the two, which is the SHA's own;
    // then move the ref only if it is still at the pin.
    private string? WriteTwoParentMerge(string target, string tree, string message)
    {
        var repositoryId = Text(Expect(_github.Send("GET", _repo), 200, $"could not read {_checkout.Origin.FullName}"), "node_id")
            ?? throw MergeStop.ToolError($"GitHub named no node id for {_checkout.Origin.FullName}");
        var created = Expect(_github.Send("POST", $"{_repo}/git/commits", new JsonObject
        {
            ["message"] = message,
            ["tree"] = tree,
            ["parents"] = new JsonArray(_pin, _sha)
        }), 201, "could not write the merge commit");
        // An all-zero afterOid would delete the ref.
        var merge = Text(created, "sha") is { } sha && FullShaRegex().IsMatch(sha) && sha.Trim('0').Length > 0
            ? sha
            : throw MergeStop.ToolError("GitHub named no merge commit");
        return MoveFromThePin(repositoryId, target, merge);
    }

    // An unforced PATCH git/refs takes any fast-forward, so a tip another merge moved into the SHA's history
    // would still pass; updateRefs with beforeOid moves the ref atomically, only from the pin. On any other
    // answer the ref itself decides, never GitHub's wording.
    private string? MoveFromThePin(string repositoryId, string target, string merge)
    {
        var reply = _github.Send("POST", "graphql", new JsonObject
        {
            ["query"] = "mutation($input: UpdateRefsInput!) { updateRefs(input: $input) { clientMutationId } }",
            ["variables"] = new JsonObject
            {
                ["input"] = new JsonObject
                {
                    ["repositoryId"] = repositoryId,
                    ["refUpdates"] = new JsonArray(new JsonObject
                    {
                        ["name"] = $"refs/heads/{target}", ["beforeOid"] = _pin, ["afterOid"] = merge, ["force"] = false
                    })
                }
            }
        });
        var errors = Items(reply.Json, "errors").Select(error => Text(error, "message") ?? "an unnamed error").ToList();
        if (reply.Status == 200 && errors.Count == 0 && At(reply.Json, "data", "updateRefs") is JsonObject)
            return merge;

        var refused = IsRefusal(reply) || reply.Status == 200 && errors.Count > 0;
        var what = refused ? $"GitHub refused to move {target} to the merge commit" : $"GitHub gave no clear answer to the move of {target} to the merge commit";
        var status = refused ? "" : $" (HTTP {reply.Status})";
        var stop = errors.Count > 0 ? MergeStop.ToolError($"{what}: {string.Join("; ", errors)}{status}") : Failed(what, reply);
        return ReadAfterTheMove(target, merge, refused, refused ? stop : stop.And($"the merge {MayHaveLanded}"));
    }

    // The ref decides what became of a move GitHub did not confirm. One it refused stays refused when the ref cannot be read; one whose
    // answer was lost may have landed until the ref shows that it did not.
    private string? ReadAfterTheMove(string target, string merge, bool refused, MergeStop stop)
    {
        try
        {
            if (ReadBranch(target) is not { } branch)
                throw refused ? Moved(target) : stop;
            var tip = TipOf(branch, target);
            if (tip == _pin)
                throw stop;
            // A later merge may have landed on top of this one before the read.
            var above = tip == merge ? "identical" : Compare(merge, tip);
            if (above is "ahead" or "identical")
                return merge;
            // A tip without the head is without the merge. When GitHub cannot compare, a lost answer stays unclear and a refusal keeps its reason.
            bool? held = above == null && !refused ? null : Contains(tip, _sha);
            return held switch { true => null, false => throw Moved(target), null => throw stop };
        }
        catch (MergeStop read) when (read != stop && read.ExitCode == ExitCodes.ToolError)
        {
            throw refused ? stop : read.And($"the merge {MayHaveLanded}");
        }
    }
}
