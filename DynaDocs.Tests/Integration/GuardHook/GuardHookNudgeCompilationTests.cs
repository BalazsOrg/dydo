namespace DynaDocs.Tests.Integration.GuardHook;

using DynaDocs.Commands;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardHookNudgeCompilationTests : GuardHookCaseBase
{
    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(GuardCommand)), Trap("the block check and the warn check each compiled every command nudge's pattern, on every allowed shell call; twin: a nudge added to dydo.json between two calls still fires")]
    [Trait("Job", "trap: DYD-1215 the block check and the warn check each compiled every command nudge's pattern, on every allowed shell call; twin: a nudge added to dydo.json between two calls still fires")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ANudgePattern_IsCompiledOncePerProcess_AndANewOneStillFires(bool codex)
    {
        await InitProjectAsync();
        var own = Guid.NewGuid().ToString("N");
        var (first, added) = ($"first-{own}", $"added-{own}");
        AddNudges((first, "First.", "notice", null));
        List<string> compiled = [];
        GuardCommand.NudgeCompiling = compiled.Add;
        try
        {
            var plain = await Call("git status", codex);
            Assert.True(plain.IsPreToolUseAllowed, plain.Stderr);

            AddNudges((added, "Added.", "block", null));
            var again = await Call("git status", codex);
            Assert.True(again.IsPreToolUseAllowed, again.Stderr);
            var refused = await Call($"echo {added}", codex);
            Assert.True(Decision(refused) == "deny", $"the added block nudge should refuse the call, but it was allowed\n{refused.Stderr}");
            Assert.Contains("BLOCKED: Added.", refused.Stderr);
        }
        finally
        {
            GuardCommand.NudgeCompiling = null;
        }

        var counts = compiled.CountBy(pattern => pattern).ToDictionary();
        Assert.True(counts.GetValueOrDefault(first) == 1, $"the configured pattern was compiled {counts.GetValueOrDefault(first)} times, expected 1");
        Assert.True(counts.GetValueOrDefault(added) == 1, $"the added pattern was compiled {counts.GetValueOrDefault(added)} times, expected 1");
        Assert.All(counts, count => Assert.True(count.Value == 1, $"compiled {count.Value} times: {count.Key}"));
    }

    private Task<CommandResult> Call(string command, bool codex) =>
        GuardWithStdinAsync(Hook("Bash", new { command }, cwd: TestDir, codex: codex));
}
