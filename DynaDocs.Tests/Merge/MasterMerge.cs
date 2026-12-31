namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using static FakeGitHub;
using static MergeScenario;

public abstract class MasterMerge : IDisposable
{
    protected const string Master = "master";
    protected const string TwoWay = "**Door:** two-way";

    private protected readonly RealMerge _m = new(into: Master) { Lead = TwoWay + "\n\nWidgets get a frame.\n\n" };

    protected MasterMerge()
    {
        _m.CommitOn(Master, "master work", ("master.txt", "master\n"), (".github/workflows/ci.yml", "on: push\n"), ("Guard/Rules.cs", "one rule\nand its long enough text\n"),
            ("dydo.json", """{ "guardPaths": [".github/", "Guard/*.cs"] }"""));
        _m.Run("switch", "ticket");
        _m.Run("merge", "--ff-only", Master);
        _m.CommitOn("ticket", "ticket work", ("ticket.txt", "ticket\n"));
    }

    public void Dispose()
    {
        _m.Dispose();
        GC.SuppressFinalize(this);
    }

    protected string AssertRefused(string refusal)
    {
        var dry = _m.Merge(dryRun: true);
        var real = _m.Merge();

        Assert.True((dry.Exit, real.Exit) == (1, 1), $"dry {dry}, real {real}");
        Assert.StartsWith(refusal, real.Stderr, StringComparison.Ordinal);
        Assert.Equal(dry.Stderr, real.Stderr);
        Assert.Empty(_m.GitHub.Writes);
        return real.Stderr;
    }

    protected string[] AssertLands()
    {
        var (pin, head) = (_m.Tip, _m.Head);

        var (exit, stdout, stderr) = _m.Merge();

        Assert.True(exit == 0, stderr);
        Assert.Contains($"merged PR #7 ({head[..12]}) into master at {pin[..12]} as {MergeSha[..12]}; PR marked merged: yes", Lines(stdout));
        Assert.Equal([$"{Repo}/git/commits", "graphql"], _m.GitHub.Writes.Select(write => write.Path));
        var commit = _m.GitHub.Writes.First().Body!;
        Assert.Equal([pin, head], commit["parents"]!.AsArray().Select(parent => parent!.GetValue<string>()));
        Assert.Equal(_m.Run("rev-parse", head + "^{tree}"), commit["tree"]!.GetValue<string>());
        var move = _m.GitHub.Writes.Last().Body!["variables"]!["input"]!["refUpdates"]!.AsArray().Single()!;
        Assert.Equal(("refs/heads/master", pin, MergeSha, false),
            (move["name"]!.GetValue<string>(), move["beforeOid"]!.GetValue<string>(), move["afterOid"]!.GetValue<string>(), move["force"]!.GetValue<bool>()));
        return Lines(stdout);
    }

    protected void ListOnMaster(string config)
    {
        _m.CommitOn(Master, "the list", ("dydo.json", config.StartsWith('[') ? $$"""{ "guardPaths": {{config}} }""" : config));
        _m.MergeInto("ticket", Master);
    }

    protected void CommitNamed(string path, string mode = "100644")
    {
        _m.Run("switch", "ticket");
        var content = mode == "160000" ? _m.Base : _m.Run("hash-object", "-w", "master.txt");
        _m.Run("-c", "core.protectNTFS=false", "update-index", "--add", "--cacheinfo", $"{mode},{content},{path}");
        _m.Run("commit", "-m", "an odd name");
    }

    private protected JsonObject ServedPull() => _m.GitHub.Send("GET", Pulls).Json!.AsObject();

    private protected void ServeBranch(string field, JsonNode? value)
    {
        var branch = BranchAt(_m.Tip);
        branch["protection"]![field] = value;
        _m.GitHub.On("GET", _m.BranchPath, Reply(200, branch));
    }

    private protected void DefaultBranchIs(string name) => _m.GitHub.On("GET", Repo,
        Reply(200, new JsonObject { ["full_name"] = "acme/widgets", ["default_branch"] = name, ["node_id"] = RepositoryId }));
}
