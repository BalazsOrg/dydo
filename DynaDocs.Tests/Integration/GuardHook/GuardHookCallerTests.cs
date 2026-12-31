namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json.Nodes;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardHookCallerTests : GuardHookCaseBase
{
    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-hook.md a sub-agent may run the dydo gate and read-only commands its work needs")]
    [Trait("Job", "contract: guard-system-hook.md a sub-agent may run the dydo gate and read-only commands its work needs")]
    [InlineData("dydo check")]
    [InlineData("dydo pr-ready --body body.md")]
    [InlineData("dydo merge 42")]
    [InlineData("dydo --help")]
    public async Task WorkerLane_AllowedDydoCommand_Passes(string command)
    {
        await InitProjectAsync("none");

        (await GuardWithStdinAsync(Bash(command, agentId: "wkr-1"))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-hook.md setup, generation and hook commands stay with the top-level session")]
    [Trait("Job", "contract: guard-system-hook.md setup, generation and hook commands stay with the top-level session")]
    [InlineData("dydo init claude")]
    [InlineData("dydo index")]
    [InlineData("dydo guard --command ls")]
    public async Task WorkerLane_TopLevelOnlyDydoCommand_IsRefused(string command)
    {
        await InitProjectAsync("none");

        var reason = (await GuardWithStdinAsync(Bash(command, agentId: "wkr-1"))).AssertPreToolUseDenied();
        var topLevel = await GuardWithStdinAsync(Bash(command));

        Assert.StartsWith("BLOCKED: Sub-agents may run only these dydo commands:", reason);
        topLevel.AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-hook.md every dydo token in a matched line is checked, after continuations are joined and quotes removed")]
    [Trait("Job", "contract: guard-system-hook.md every dydo token in a matched line is checked, after continuations are joined and quotes removed")]
    [InlineData("dydo check && dydo init", "deny")]
    [InlineData("dydo check $(dydo init)", "deny")]
    [InlineData("dydo check dydo src", "deny")]
    [InlineData("dydo check; d\"y\"do index", "deny")]
    [InlineData("find dydo -name '*.md'", "allow")]
    [InlineData("echo dydo sync", "allow")]
    public async Task WorkerLane_EveryDydoTokenInTheLine_IsChecked(string command, string decision)
    {
        await InitProjectAsync("none");

        Assert.Equal(decision, Decision(await GuardWithStdinAsync(Bash(command, agentId: "wkr-1"))));
    }

    private string ClaudeRead => Hook("Read", new { file_path = "src/app.cs" });

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-hook.md the daily validation is report-only and never blocks; dydo-commands-utilities.md it prints validate's warning when the settings are missing, cannot be read, do not run the guard or are not valid settings JSON; trap: a Claude project ran without its guard hook")]
    [Trait("Job", "contract: guard-system-hook.md the daily validation is report-only and never blocks; dydo-commands-utilities.md it prints validate's warning when the settings are missing, cannot be read, do not run the guard or are not valid settings JSON; trap: DYD-501 a Claude project ran without its guard hook")]
    [InlineData("hooks removed")]
    [InlineData("settings deleted")]
    [InlineData("malformed settings")]
    [InlineData("valid JSON, not an object")]
    [InlineData("lone surrogate escape")]
    [InlineData("settings that cannot be opened")]
    public async Task DailyValidation_ReportsAMissingClaudeGuard_AndAllowsTheCall(string drift)
    {
        await InitProjectAsync("claude");
        var settings = Path.Combine(TestDir, ".claude", "settings.json");
        if (drift == "settings deleted") File.Delete(settings);
        else if (drift == "malformed settings") File.WriteAllText(settings, "{\"hooks\":");
        else if (drift == "valid JSON, not an object") File.WriteAllText(settings, "[]");
        else if (drift == "lone surrogate escape") File.WriteAllText(settings, """{"\uD800":0}""");
        else if (drift == "hooks removed")
        {
            var json = JsonNode.Parse(File.ReadAllText(settings))!.AsObject();
            Assert.True(json.Remove("hooks"));
            File.WriteAllText(settings, json.ToJsonString());
        }

        CommandResult result;
        using (drift == "settings that cannot be opened" ? MakeUnopenable(settings) : null)
            result = await GuardWithStdinAsync(ClaudeRead, "--host", "claude");

        result.AssertPreToolUseAllowed();
        Assert.StartsWith("Daily validation found issues:", result.Stderr);
        Assert.Contains("[warning] .claude/settings.json: Cannot confirm the dydo guard for a fresh clone", result.Stderr);
        if (drift == "settings that cannot be opened") Assert.Contains("the file cannot be read", result.Stderr);
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-hook.md the validation is a throttled daily job: a second call the same day does not repeat it")]
    [Trait("Job", "contract: guard-system-hook.md the validation is a throttled daily job: a second call the same day does not repeat it")]
    public async Task DailyValidation_RunsOncePerDay()
    {
        await InitProjectAsync("claude");
        File.Delete(Path.Combine(TestDir, ".claude", "settings.json"));

        var first = await GuardWithStdinAsync(ClaudeRead, "--host", "claude");
        var second = await GuardWithStdinAsync(ClaudeRead, "--host", "claude");

        Assert.Contains("Daily validation found issues:", first.Stderr);
        second.AssertPreToolUseAllowed();
        Assert.Equal("", second.Stderr);
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the daily validation created dydo state outside the dydo root")]
    [Trait("Job", "trap: DYD-39 the daily validation created dydo state outside the dydo root")]
    [InlineData("nested directory of a project")]
    [InlineData("no dydo.json")]
    [InlineData("malformed dydo.json")]
    public async Task DailyValidation_LeavesNoDydoStateOutsideTheDydoRoot(string where)
    {
        if (where == "nested directory of a project") await InitProjectAsync("none");
        else if (where == "malformed dydo.json") WriteFile("dydo.json", "{not valid json}");
        var nested = Path.Combine(TestDir, "src", "feature");
        Directory.CreateDirectory(nested);
        var rootDydoBefore = Directory.Exists(DydoDir);
        Environment.CurrentDirectory = nested;

        await GuardWithStdinAsync(Bash("git status"));

        Assert.False(Directory.Exists(Path.Combine(nested, "dydo")), "a dydo folder appeared where the guard ran");
        Assert.Equal(rootDydoBefore, Directory.Exists(DydoDir));
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a here-string backtick crashed the shell reader and the catch-all allowed a protected delete")]
    [Trait("Job", "trap: DYD-431 A-02/A-02b a here-string backtick crashed the shell reader and the catch-all allowed a protected delete")]
    [InlineData("<<<`rm dydo.json`")]
    [InlineData("<<<`\nrm dydo.json")]
    public async Task HereStringBacktick_IsRefused_NotFailedOpen(string command)
    {
        await InitProjectAsync("none");

        var result = await GuardWithStdinAsync(Bash(command));

        Assert.DoesNotContain("internal error", result.Stderr);
        result.AssertPreToolUseDenied();
    }

    [Fact]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the must-allow twin: a fix that refused every here-string backtick would block valid bash")]
    [Trait("Job", "trap: DYD-881 the must-allow twin: a fix that refused every here-string backtick would block valid bash")]
    public async Task HereStringClosedBacktick_IsAllowed()
    {
        await InitProjectAsync("none");

        var result = await GuardWithStdinAsync(Bash("cat <<< `echo hi`"));

        Assert.DoesNotContain("internal error", result.Stderr);
        result.AssertPreToolUseAllowed();
    }
}
