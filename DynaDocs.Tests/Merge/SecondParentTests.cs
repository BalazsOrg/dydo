namespace DynaDocs.Tests.Merge;

using DynaDocs.Services.Merge;
using DynaDocs.Utils;
using Dytest.TestTags;
using static FakeGitHub;
using static MergeScenario;

[Collection("Integration")]
public sealed class SecondParentTests
{
    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("a pinned first parent hides a different second parent")]
    [Trait("Job", "trap: DYD-903 a pinned first parent hides a different second parent")]
    public void WrongSecondParent_ReportsTheLandedMergeAsAnError()
    {
        const string otherHead = "0123456789abcdef0123456789abcdef01234568";
        var (exit, stdout, stderr) = LandOnce(otherHead);

        Assert.Equal(ExitCodes.ToolError, exit);
        Assert.Equal(
            $"error: PR #{Number} merged into {Target} as {MergeSha[..12]}, but its "
            + $"second parent is {otherHead}, not the reviewed head {Sha}; "
            + "the merge landed and its actual parents need merge review" + Environment.NewLine,
            stderr);
        Assert.DoesNotContain($"merged PR #{Number}", stdout);
    }

    [Fact]
    [Feature("dydo.merge"), IntegrationTest(typeof(PullRequestMerge)), Trap("rejecting the reviewed head as the second parent")]
    [Trait("Job", "trap: DYD-903 rejecting the reviewed head as the second parent")]
    public void ReviewedHeadAsSecondParent_ReportsSuccess()
    {
        var (exit, stdout, stderr) = LandOnce(Sha);

        Assert.Equal(ExitCodes.Success, exit);
        Assert.Contains($"merged PR #{Number}", stdout);
        Assert.Contains(MergeSha[..12], stdout);
        Assert.Empty(stderr);
    }

    private static (int Exit, string Stdout, string Stderr) LandOnce(string secondParent)
    {
        using var scenario = new MergeScenario();
        var landed = MergeCommitJson(Tip);
        landed["parents"]![1]!["sha"] = secondParent;
        scenario.GitHub.On("GET", MergeCommit, Reply(200, landed));

        var result = scenario.Merge(sha: Sha, pin: Tip);

        var write = Assert.Single(scenario.GitHub.Writes);
        Assert.Equal(("POST", Merges), (write.Method, write.Path));
        Assert.Equal(Target, write.Body!["base"]!.GetValue<string>());
        Assert.Equal(Sha, write.Body!["head"]!.GetValue<string>());
        return result;
    }
}
