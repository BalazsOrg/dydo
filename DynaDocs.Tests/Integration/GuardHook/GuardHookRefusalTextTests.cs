namespace DynaDocs.Tests.Integration.GuardHook;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardHookRefusalTextTests : GuardHookCaseBase
{
    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the refusal of cd FOLDER && COMMAND told the agent to run COMMAND alone, which acts on the project instead of the folder")]
    [Trait("Job", "trap: DYD-4422 the refusal of cd FOLDER && COMMAND told the agent to run COMMAND alone, which acts on the project instead of the folder")]
    [InlineData("Bash", "cd build && git clean -fdx", "build", "git clean")]
    [InlineData("Bash", "cd out/lib && rm -rf ./*", "out/lib", "rm -rf")]
    [InlineData("Bash", "cd \"my notes\"; rm -f *.md", "my notes", "rm -f")]
    [InlineData("Bash", "pushd out && rm -rf lib", "out", "rm -rf")]
    [InlineData("PowerShell", "Set-Location out; Remove-Item lib -Recurse", "out", "Remove-Item")]
    public async Task ACommandChainedToCd_IsNeverOfferedWithoutIt(string tool, string command, string folder, string rest)
    {
        await InitProjectAsync("none");

        foreach (var codex in new[] { false, true })
        {
            var reason = (await GuardWithStdinAsync(Hook(tool, new { command }, codex: codex))).AssertPreToolUseDenied();

            Assert.StartsWith("BLOCKED: Don't chain cd", reason);
            Assert.DoesNotContain(rest, reason);
            Assert.Contains($"meant for {folder}: don't run it from the folder you are in", reason);
        }
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a nudge that offers dydo's own form of a command left out the folder change in front of it, so following it ran dydo on this project; twin: a command that is all one call gets no extra line")]
    [Trait("Job", "trap: DYD-4422 a nudge that offers dydo's own form of a command left out the folder change in front of it, so following it ran dydo on this project; twin: a command that is all one call gets no extra line")]
    [InlineData("cd ../other && npx dydo fix docs", true)]
    [InlineData("pushd ../other; bash -c 'dydo fix docs'", true)]
    [InlineData("npx dydo fix docs", false)]
    public async Task AnOfferedDydoCommand_SaysThatTheRestStays(string command, bool partial)
    {
        await InitProjectAsync("none");

        var reason = (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseDenied();

        Assert.Contains("Just use: dydo fix docs", reason);
        Assert.Equal(partial, reason.Contains("Change only that part of your command", StringComparison.Ordinal));
    }
}
