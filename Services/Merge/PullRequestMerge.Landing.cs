namespace DynaDocs.Services.Merge;

using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DynaDocs.Utils;
using static CommitSha;
using static GitHubJson;

/// <summary>The writes of <c>dydo merge</c>, and the check of what they landed.</summary>
internal sealed partial class PullRequestMerge
{
    // GitHub cannot make POST /merges conditional on a tip: the ref is read again just before it, and
    // CheckLanded reads the merge's first parent after it; a move in between still lands, and says so.
    /// <summary>The merge commit's SHA, or null when the SHA was already in the base (204).</summary>
    private string? PostMerge(string target, string message)
    {
        AtThePin(ReadBranch(target) ?? throw Moved(target), target);
        var reply = _github.Send("POST", $"{_repo}/merges",
            new JsonObject { ["base"] = target, ["head"] = _sha, ["commit_message"] = message });
        return reply.Status switch
        {
            201 => Text(reply.Json, "sha") ?? throw MergeStop.ToolError($"GitHub merged PR #{_number} but named no merge commit"),
            204 => null,
            409 => throw MergeStop.Refused($"{Short(_sha)} conflicts with {target}; the change's own captain resolves it on its branch, and the resolution gets a new Review"),
            404 => throw Moved(target),
            _ => throw Failed($"GitHub refused the merge of PR #{_number}", reply)
        };
    }

    private void CheckLanded(string target, string merge, string tree)
    {
        var commit = Expect(_github.Send("GET", $"{_repo}/git/commits/{merge}"), 200, $"{Landed(target, merge)} parents could not be read; {ReviewParents}");
        HoldToPins(target, merge, (Text(commit, "tree", "sha") ?? "unnamed", [.. Items(commit, "parents").Select(parent => Text(parent, "sha") ?? "unnamed")]), (_pin, tree));
    }

    // GitHub says the PR is merged: it marks it so, or answers that the target holds the SHA. Only the branch shows what landed,
    // and its reads can lag behind, so it is read again after each pause; then the landing is unverified.
    private int Merged(PullRequest pull)
    {
        for (var attempt = 0; ; attempt++)
        {
            var tip = ReadBranch(pull.Base) is { } branch ? TipOf(branch, pull.Base) : null;
            if (tip != null && Integrated(pull, tip))
                return ExitCodes.Success;
            if (attempt == RereadPauses.Length)
                throw MergeStop.ToolError($"GitHub says PR #{_number} ({Short(_sha)}) is already merged into {pull.Base}, but {pull.Base} "
                    + (tip == null ? "is gone" : $"at {Short(tip)} does not hold it")
                    + "; what landed is unverified - rerun, and do not count it as landed before that");
            _wait(RereadPauses[attempt]);
        }
    }

    // Whether the target at the tip holds the SHA, after checking the commit that landed this PR: a rerun must not turn a bad
    // landing into success, or into nothing merged. The commit is known by the PR it names, not by the parents under check; its
    // pin is the one its trailer records, since the caller may pin the tip it moved to, and one dydo did not write records none.
    // A SHA with no landing of its own came in with another PR, whose own merge was checked.
    private bool Integrated(PullRequest pull, string tip)
    {
        _commits.Require(tip, _sha);
        if (_commits.LandingOf(tip, _number, _sha) is { } merge)
        {
            var landed = _commits.Read(merge);
            var pin = TargetTipRegex().Matches(_commits.Message(merge)).LastOrDefault()?.Groups["pin"].Value ?? landed.Parents[0];
            HoldToPins(pull.Base, merge, landed, (pin, _commits.Merge(landed.Parents[0], _sha).Tree));
        }
        if (!Contains(tip, _sha))
            return false;
        Console.WriteLine($"already integrated (no new merge commit): PR #{_number} ({Short(_sha)}) is in {pull.Base}");
        return true;
    }

    [GeneratedRegex(@"^Target-Tip: (?<pin>[0-9a-f]{40})$", RegexOptions.Multiline)]
    private static partial Regex TargetTipRegex();

    private const string ReviewParents = "the merge landed and its actual parents need merge review";

    private string Landed(string target, string merge) => $"PR #{_number} merged into {target} as {Short(merge)}, but its";

    // What landed is checked against what was approved: the pin and the head as its only parents, in that
    // order, and the tree git gives for them. A difference is a merge that landed, never a refusal to retry.
    private void HoldToPins(string target, string merge, (string Tree, IReadOnlyList<string> Parents) actual, (string Pin, string? Tree) approved)
    {
        var landed = Landed(target, merge);
        var (first, second) = (actual.Parents.ElementAtOrDefault(0) ?? "unnamed", actual.Parents.ElementAtOrDefault(1) ?? "unnamed");
        if (first != approved.Pin)
            throw MergeStop.ToolError($"{landed} first parent is {Short(first)}, not the pinned {Short(approved.Pin)}; {ReviewParents}");
        if (second != _sha)
            throw MergeStop.ToolError($"{landed} second parent is {second}, not the reviewed head {_sha}; {ReviewParents}");
        if (actual.Parents.Count > 2)
            throw MergeStop.ToolError($"{landed} parents number {actual.Parents.Count}, not two; {ReviewParents}");
        if (actual.Tree != approved.Tree)
            throw MergeStop.ToolError($"{landed} tree is {actual.Tree}, not {approved.Tree ?? "a conflict"}, git's automatic merge of its parents; "
                + "the merge landed and its actual tree needs merge review");
    }

    // The base tip is an ancestor of the SHA, so GitHub would fast-forward and leave no merge commit:
    // write the two-parent commit on the pin, with the tree git gives for the two, which is the SHA's own;
    // then move the ref only if it is still at the pin.
    private string WriteTwoParentMerge(string target, string tree, string message)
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
    private string MoveFromThePin(string repositoryId, string target, string merge)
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

        var tip = TipOf(ReadBranch(target) ?? throw Moved(target), target);
        // A later merge may have landed on top of this one before the read.
        if (tip == merge || tip != _pin && Contains(tip, merge))
            return merge;
        if (tip != _pin)
            throw Moved(target);
        var what = $"GitHub refused to move {target} to the merge commit";
        throw errors.Count > 0 ? MergeStop.ToolError($"{what}: {string.Join("; ", errors)}") : Failed(what, reply);
    }
}
