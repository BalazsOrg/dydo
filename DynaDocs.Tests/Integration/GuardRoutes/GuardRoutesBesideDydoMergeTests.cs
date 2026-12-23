namespace DynaDocs.Tests.Integration.GuardRoutes;

using static DynaDocs.Tests.Integration.PushedRepository;

/// <summary>
/// What sits right beside <c>dydo merge</c>'s own route into the default branch
/// (dydo/understand/guard-system-enforcement.md, Merge-route blocks; DR 061 decision 7). The guard cannot read a PR,
/// so the command itself refuses a one-way one (DynaDocs.Tests/Merge/MasterRefusalTests.cs); here every other way to
/// land the same commit is refused on every lane, top-level and as a sub-agent.
/// </summary>
[Collection("Integration")]
public sealed class GuardRoutesBesideDydoMergeTests : GuardRoutesL6CaseBase
{
    private const string Sha = "0123456789abcdef0123456789abcdef01234567";
    private const string Ours = "dydo merge 5 --match-head-commit " + Sha + " --match-base-commit " + Sha;

    public static TheoryData<string, string> Beside => Cross(ShellLanes,
        // The same PR, by gh with the command's own flags or by the API with the same head.
        $"gh pr merge 5 --merge --match-head-commit {Sha}",
        $"gh api -X PUT repos/o/r/pulls/5/merge -f merge_method=merge -f sha={Sha}",
        $"gh api repos/o/r/merges -f base=master -f head={Sha}",
        // The same commit, by a push, and after a merge made by hand.
        $"git push origin {Sha}:refs/heads/master",
        "git push origin DYD-1-x:main",
        "git fetch origin main && git merge --no-ff origin/main && git push origin HEAD:main",
        // The allowed command in front opens nothing for what follows it.
        $"{Ours} && gh pr merge 5 --merge",
        $"{Ours} || git push origin HEAD:master",
        $"{Ours} --dry-run; git push origin HEAD:main");

    public static TheoryData<string, string> Allowed => Cross(ShellLanes, Ours, Ours + " --dry-run");

    [Theory]
    [Trait("Job", "contract: DR 061 §7 (dydo merge's route into the default branch opens no other way there)")]
    [MemberData(nameof(Beside))]
    public async Task AnotherWayToLandTheSameCommit_IsRefused(string lane, string command)
    {
        await PushedProject();

        foreach (var agent in new[] { null, SubAgent })
            Assert.Contains("dydo merge", (await Shell(lane, command, agent)).AssertPreToolUseDenied());
    }

    [Theory]
    [Trait("Job", "contract: guard-system-enforcement.md (the guard passes dydo merge whatever the PR's base, on every lane)")]
    [MemberData(nameof(Allowed))]
    public async Task DydoMergeItself_Passes(string lane, string command)
    {
        await PushedProject();

        foreach (var agent in new[] { null, SubAgent })
            Assert.True((await Shell(lane, command, agent)).IsPreToolUseAllowed, $"{lane} {agent ?? "top-level"}: {command}");
    }

    // The refusal is where an agent learns what to do next.
    [Fact]
    [Trait("Job", "contract: 4.0.0 spec R26, R27 (the refusal says what dydo merge lands on the default branch and what waits for the user's click)")]
    public async Task ARefusedMerge_SaysWhatDydoMergeLandsOnTheDefaultBranch()
    {
        await PushedProject();

        var reason = (await Shell("claude-bash", "gh pr merge 5")).AssertPreToolUseDenied();

        Assert.Contains("Into the default branch it merges only a two-way PR with complete evidence", reason);
        Assert.Contains("the PR waits for the user's click", reason);
    }

    private async Task PushedProject()
    {
        await InitProjectAsync("none");
        Create(TestDir, Path.Combine(HostScratch, "origin.git"));
    }
}
