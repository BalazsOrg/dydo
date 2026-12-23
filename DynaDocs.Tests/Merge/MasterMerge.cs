namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// <see cref="RealMerge"/> into <c>master</c>, GitHub's default branch, with everything the route asks for in place: the
/// PR's body opens with a two-way door line, its head holds master's tip, and master's <c>dydo.json</c> lists
/// what guards master. A case changes the one thing it is about. Every GitHub is canned, so nothing here can reach a real master.
/// </summary>
public abstract class MasterMerge : IDisposable
{
    protected const string Master = "master";
    protected const string TwoWay = "**Door:** two-way";

    private protected readonly RealMerge _m = new(into: Master) { Lead = TwoWay + "\n\nWidgets get a frame.\n\n" };

    protected MasterMerge()
    {
        _m.CommitOn(Master, "master work", ("master.txt", "master\n"), ("dydo.json", """{ "guardPaths": [".github/", "Guard/*.cs"] }"""));
        _m.Run("switch", "ticket");
        _m.Run("merge", "--ff-only", Master);
        _m.CommitOn("ticket", "ticket work", ("ticket.txt", "ticket\n"));
    }

    public void Dispose()
    {
        _m.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Refused with this line, the same in a dry run and a real one, and nothing is written.</summary>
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

    /// <summary>Lands by a two-parent commit and an unforced move of master from the pin, never by GitHub's own merge call.</summary>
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

    /// <summary>GitHub's answer for the open PR, which a case may edit and serve again.</summary>
    private protected JsonObject ServedPull() => _m.GitHub.Send("GET", Pulls).Json!.AsObject();

    private protected void ServeBranch(string field, JsonNode value)
    {
        var branch = BranchAt(_m.Tip);
        branch["protection"]![field] = value;
        _m.GitHub.On("GET", _m.BranchPath, Reply(200, branch));
    }

    private protected void DefaultBranchIs(string name) => _m.GitHub.On("GET", Repo,
        Reply(200, new JsonObject { ["full_name"] = "acme/widgets", ["default_branch"] = name, ["node_id"] = RepositoryId }));
}
