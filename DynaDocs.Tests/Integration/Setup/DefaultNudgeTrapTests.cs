namespace DynaDocs.Tests.Integration.Setup;

using System.Text.Json;

/// <summary>
/// The nudges a fresh <c>dydo init</c> ships, met by an agent's Bash call at the guard hook. Each row
/// is a ported trap from the old configuration tests: a shipped pattern that once missed a real
/// command, or read one past the guard's match budget.
/// </summary>
[Collection("Integration")]
public sealed class DefaultNudgeTrapTests : SetupCaseBase
{
    private const string NoReviewBlock = "carries no review block";
    private const string PollLoop = "poll-loop";

    private async Task<CommandResult> BashAsync(string command)
    {
        await InitAsync("none");
        var payload = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["session_id"] = "setup-default-nudges",
            ["hook_event_name"] = "PreToolUse",
            ["tool_name"] = "Bash",
            ["tool_input"] = new Dictionary<string, string> { ["command"] = command },
        });
        return await GuardWithStdinAsync(payload);
    }

    private static void AssertVerdict(CommandResult result, string? warning)
    {
        if (warning is null)
            result.AssertPreToolUseAllowed();
        else
            Assert.Contains(warning, result.AssertPreToolUseDenied());
    }

    [Theory]
    [InlineData("FOO=1 gh pr create --fill", NoReviewBlock)]
    [InlineData("env gh pr create --fill", NoReviewBlock)]
    [InlineData("env -i -u GH_TOKEN -- GH_REPO=acme/lc gh pr create --fill", NoReviewBlock)]
    [InlineData("TITLE=release\\ notes gh pr create --fill", NoReviewBlock)]
    [Trait("Job", "trap: DYD-736: a gh pr create behind assignments or env slipped past the shipped review-block nudge")]
    public async Task APrefixedPrCreate_MeetsTheReviewBlockNudge(string command, string warning) =>
        AssertVerdict(await BashAsync(command), warning);

    [Theory]
    [InlineData("until [ -s /tmp/claude/foo ]; do sleep 1; done", PollLoop)]
    [InlineData("until  [ -e foo ]; do :; done", PollLoop)]
    [InlineData("for i in {1..30}; do test -f x; sleep 1; done", null)]
    [InlineData("while [ ! -f x ]; do sleep 1; done", null)]
    [Trait("Job", "trap: issue 0177: open-ended until-loops hung agents; the shipped poll-loop nudge warns on them and passes bounded loops (its twin)")]
    public async Task AnOpenEndedUntilLoop_MeetsThePollLoopNudge(string command, string? warning) =>
        AssertVerdict(await BashAsync(command), warning);

    [Theory]
    [InlineData("env {0}x", null)]
    [InlineData("env {0}gh pr create --fill", NoReviewBlock)]
    [Trait("Job", "trap: Round 1 N2 regex budget: a long env option chain is read within the guard's match budget")]
    public async Task ALongEnvOptionChain_IsReadWithinTheBudget(string template, string? warning) =>
        AssertVerdict(await BashAsync(string.Format(template, string.Concat(Enumerable.Repeat("-u ", 400)))), warning);
}
