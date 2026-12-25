namespace DynaDocs.Tests.Integration.GuardRoutes;

using static DynaDocs.Tests.Integration.PushedRepository;

/// <summary>
/// The guard beside <c>dydo merge</c>'s route into the default branch (dydo/understand/guard-system-enforcement.md,
/// Merge-route blocks; DR 061 decision 7): the allowed command in front of a raw merge or push does not carry it
/// through. <see cref="GuardRoutesMergeTests"/> holds the raw routes on their own, and that <c>dydo merge</c> passes.
/// The guard cannot read a PR, so <c>dydo merge</c> itself refuses a one-way one. Open among others, which the page lists
/// or a ticket holds: a push after a checkout on the same line (DYD-887) and five raw API writes to a branch (DYD-4024).
/// </summary>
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
    [Trait("Job", "contract: DR 061 §7 (a raw merge or a push to the default branch is refused behind dydo merge on the same line too)")]
    [MemberData(nameof(AfterDydoMerge))]
    public async Task ARawRouteBehindDydoMerge_IsRefused(string lane, string command)
    {
        await PushedProject();

        foreach (var agent in new[] { null, SubAgent })
            Assert.Contains("dydo merge", (await Shell(lane, command, agent)).AssertPreToolUseDenied());
    }

    // The refusal is where an agent learns what to do next: a PR that only lacks evidence is its officer's to finish.
    [Fact]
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
