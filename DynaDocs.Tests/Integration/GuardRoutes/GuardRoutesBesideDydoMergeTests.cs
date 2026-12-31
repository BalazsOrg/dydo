namespace DynaDocs.Tests.Integration.GuardRoutes;

using Dytest.TestTags;
using static DynaDocs.Tests.Integration.PushedRepository;

[Collection("Integration")]
public sealed class GuardRoutesBesideDydoMergeTests : GuardRoutesL6CaseBase
{
    private const string Sha = "0123456789abcdef0123456789abcdef01234567";
    private const string Ours = "dydo merge 5 --match-head-commit " + Sha + " --match-base-commit " + Sha;

    public static TheoryData<string, string> AfterDydoMerge => Cross(ShellLanes,
        $"{Ours} && gh pr merge 5 --merge",
        $"{Ours} || git push origin HEAD:master",
        $"{Ours} --dry-run; git push origin HEAD:main");

    [Theory]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("DR 061 §7 (a raw merge or a push to the default branch is refused behind dydo merge on the same line too)")]
    [Trait("Job", "contract: DR 061 §7 (a raw merge or a push to the default branch is refused behind dydo merge on the same line too)")]
    [MemberData(nameof(AfterDydoMerge))]
    public async Task ARawRouteBehindDydoMerge_IsRefused(string lane, string command)
    {
        await PushedProject();

        foreach (var agent in new[] { null, SubAgent })
            Assert.Contains("dydo merge", (await Shell(lane, command, agent)).AssertPreToolUseDenied());
    }

    [Fact]
    [Feature("dydo.guard.routes"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("the refusal names dydo merge's route into the default branch, what waits for the user's click there and what does not")]
    [Trait("Job", "contract: DYD-1207 (the refusal names dydo merge's route into the default branch, what waits for the user's click there and what does not)")]
    public async Task ARefusedMerge_NamesTheRouteIntoTheDefaultBranch()
    {
        await PushedProject();

        var reason = (await Shell("claude-bash", "gh pr merge 5")).AssertPreToolUseDenied();

        Assert.Contains("Into the default branch it lands only a two-way PR. A one-way PR, or one it cannot judge, waits for", reason);
        Assert.Contains("the user's click; any other refusal says what to fix before a rerun.", reason);
    }

    private async Task PushedProject()
    {
        await InitProjectAsync("none");
        Create(TestDir, Path.Combine(HostScratch, "origin.git"));
    }
}
