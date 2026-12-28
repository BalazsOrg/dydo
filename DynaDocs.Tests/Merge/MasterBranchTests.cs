namespace DynaDocs.Tests.Merge;

using System.Text.Json.Nodes;
using DynaDocs.Commands;
using Dytest.TestTags;
using static FakeGitHub;
using static MergeScenario;

/// <summary>
/// Which branch counts as the default branch <c>dydo merge</c> may merge a two-way PR into (DR 061 §2).
/// </summary>
[Collection("Integration")]
public sealed class MasterBranchTests : MasterMerge
{
    [Theory]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("the default branch's refusal is lifted for master or main alone, and only where GitHub and origin/HEAD agree")]
    [Trait("Job", "contract: DR 061 §2 (the default branch's refusal is lifted for master or main alone, and only where GitHub and origin/HEAD agree)")]
    [InlineData("master", "trunk", null, "refused: master is a default branch name (this repository's default is trunk)")]
    [InlineData("master", "master", "trunk", "refused: master is this repository's default branch, but the local origin/HEAD names trunk")]
    [InlineData("master", "feature/x", "master", "refused: master is this repository's default branch (master)")]
    [InlineData("trunk", "trunk", null, "refused: trunk is this repository's default branch (trunk)")]
    [InlineData("Master", "Master", null, "refused: Master is this repository's default branch (Master)")]
    public void AnyOtherDefaultBranch_IsRefused(string target, string defaultBranch, string? originHead, string refusal)
    {
        if (originHead != null)
            _m.Run("symbolic-ref", "refs/remotes/origin/HEAD", "refs/remotes/origin/" + originHead);
        DefaultBranchIs(defaultBranch);
        _m.Arrange = () =>
        {
            var pull = ServedPull();
            pull["base"]!["ref"] = target;
            _m.GitHub.On("GET", Pulls, Reply(200, pull));
        };

        AssertRefused(refusal);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(MergeCommand)), Contract("main is the route's other name")]
    [Trait("Job", "contract: DR 061 §2 (main is the route's other name)")]
    public void Main_IsMergedIntoLikeMaster()
    {
        using var main = new RealMerge(into: "main") { Lead = TwoWay + "\n\n" };
        main.GitHub.On("GET", Repo, Reply(200, new JsonObject { ["full_name"] = "acme/widgets", ["default_branch"] = "main", ["node_id"] = RepositoryId }));
        main.CommitOn("main", "a list", ("dydo.json", """{ "guardPaths": [] }"""));
        main.MergeInto("ticket", "main");
        main.CommitOn("ticket", "ticket work", ("ticket.txt", "ticket\n"));

        var (exit, stdout, stderr) = main.Merge(dryRun: true);

        Assert.True(exit == 0, stderr);
        Assert.Contains($"would merge {main.Head[..12]} into main at {main.Tip[..12]} (PR #7)", Lines(stdout));
    }
}
