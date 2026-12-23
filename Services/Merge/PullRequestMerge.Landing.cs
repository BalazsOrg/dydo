namespace DynaDocs.Services.Merge;

using System.Text.Json.Nodes;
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
        PinnedBranch(target);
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

    // What landed is checked against what was approved: the pin and the head as its only parents, in that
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
        if (tip == merge)
            return merge;
        if (tip != _pin)
            throw Moved(target);
        var what = $"GitHub refused to move {target} to the merge commit";
        throw errors.Count > 0 ? MergeStop.ToolError($"{what}: {string.Join("; ", errors)}") : Failed(what, reply);
    }
}
