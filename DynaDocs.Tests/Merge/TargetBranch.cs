namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Services.Merge;
using static FakeGitHub;
using static MergeScenario;

internal sealed class TargetBranch
{
    public const string RefName = "refs/heads/" + Target;

    private readonly Dictionary<string, string[]> _parents;
    private readonly string? _landsMeanwhile;

    public TargetBranch(FakeGitHub github, Dictionary<string, string[]> parents, string? landsMeanwhile = null)
    {
        _parents = parents;
        _landsMeanwhile = landsMeanwhile;
        github.On("GET", Branch, _ => Reply(200, BranchAt(Tip)));
        github.On("POST", $"{Repo}/git/commits", WriteCommit);
        github.On("PATCH", $"{Repo}/git/refs/heads/{Target}", Patch);
        github.On("POST", "graphql", UpdateRefs);
        if (landsMeanwhile != null)
            github.On("GET", Compare(MergeSha, landsMeanwhile), _ => Reply(200, new JsonObject { ["status"] = Reaches(landsMeanwhile, MergeSha) ? "ahead" : "diverged" }));
    }

    public string Tip { get; private set; } = MergeScenario.Tip;

    private GitHubReply WriteCommit(JsonObject? commit)
    {
        _parents[MergeSha] = [.. commit!["parents"]!.AsArray().Select(parent => parent!.GetValue<string>())];
        Tip = _landsMeanwhile ?? Tip;
        return Reply(201, new JsonObject { ["sha"] = MergeSha });
    }

    private GitHubReply Patch(JsonObject? update)
    {
        var after = update!["sha"]!.GetValue<string>();
        if (update["force"]?.GetValue<bool>() != true && !Reaches(after, Tip))
            return Reply(422, """{ "message": "Update is not a fast forward" }""");
        Tip = after;
        return Reply(200, new JsonObject { ["object"] = new JsonObject { ["sha"] = after } });
    }

    private GitHubReply UpdateRefs(JsonObject? request)
    {
        if (request!["variables"]?["input"]?["repositoryId"]?.GetValue<string>() != RepositoryId)
            return Reply(200, """{ "data": null, "errors": [ { "type": "NOT_FOUND", "message": "Could not resolve to a node" } ] }""");
        var update = request["variables"]!["input"]!["refUpdates"]!.AsArray().Single()!;
        var before = update["beforeOid"]?.GetValue<string>();
        var after = update["afterOid"]!.GetValue<string>();
        var fastForward = update["force"]?.GetValue<bool>() == true || Reaches(after, Tip);
        if (update["name"]!.GetValue<string>() != RefName || before != null && before != Tip || !fastForward)
            return Reply(200, """{ "data": { "updateRefs": null }, "errors": [ { "type": "UNPROCESSABLE", "message": "A ref update was rejected" } ] }""");
        Tip = after;
        return Reply(200, """{ "data": { "updateRefs": { "clientMutationId": null } } }""");
    }

    private bool Reaches(string commit, string ancestor) =>
        commit == ancestor || _parents.GetValueOrDefault(commit, []).Any(parent => Reaches(parent, ancestor));
}
