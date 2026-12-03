namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json.Nodes;

/// <summary>
/// Who calls and what rides along: the sub-agent's worker lane, the daily validation the hook
/// carries, and calls whose reading once crashed the guard into allowing them
/// (dydo/understand/guard-system-hook.md).
/// </summary>
[Collection("Integration")]
public sealed class GuardHookCallerTests : GuardHookCaseBase
{
    // ---- Worker lane: a call carrying agent_id ----

    [Theory]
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

    // The same command passes a top-level call: the caller kind decides, not the command.
    [Theory]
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

    // A line the 3.3.0 pattern does not match passes as before; a matched one passes only when
    // every dydo token followed by a word is followed by an allowed one.
    [Theory]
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

    // ---- Daily validation ----

    private string ClaudeRead => Hook("Read", new { file_path = "src/app.cs" });

    // Each way the settings read can fail is one row: a parse error, a lone surrogate escape (it
    // parses, then throws once its string is read), a file another process holds open exclusively,
    // and, where POSIX modes decide it, a file without read permission.
    [SkippableTheory]
    [Trait("Job", "contract: guard-system-hook.md the daily validation is report-only and never blocks; dydo-commands-utilities.md it prints validate's warning when the settings are missing, cannot be read, do not run the guard or are not valid settings JSON; trap: DYD-501 a Claude project ran without its guard hook")]
    [InlineData("hooks removed")]
    [InlineData("settings deleted")]
    [InlineData("malformed settings")]
    [InlineData("valid JSON, not an object")]
    [InlineData("lone surrogate escape")]
    [InlineData("settings held open exclusively")]
    [InlineData("settings without read permission")]
    public async Task DailyValidation_ReportsAMissingClaudeGuard_AndAllowsTheCall(string drift)
    {
        Skip.If(drift == "settings without read permission" && OperatingSystem.IsWindows(),
            "POSIX modes decide whether the file can be read.");
        (await InitProjectAsync("claude")).AssertSuccess();
        var settings = Path.Combine(TestDir, ".claude", "settings.json");
        FileStream? holder = null;
        if (drift == "settings deleted") File.Delete(settings);
        else if (drift == "malformed settings") File.WriteAllText(settings, "{\"hooks\":");
        else if (drift == "valid JSON, not an object") File.WriteAllText(settings, "[]");
        else if (drift == "lone surrogate escape") File.WriteAllText(settings, """{"\uD800":0}""");
        else if (drift == "settings held open exclusively") holder = new FileStream(settings, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        else if (drift == "settings without read permission" && !OperatingSystem.IsWindows()) File.SetUnixFileMode(settings, UnixFileMode.None);
        else
        {
            var json = JsonNode.Parse(File.ReadAllText(settings))!.AsObject();
            Assert.True(json.Remove("hooks"));
            File.WriteAllText(settings, json.ToJsonString());
        }

        CommandResult result;
        using (holder)
            result = await GuardWithStdinAsync(ClaudeRead, "--host", "claude");

        result.AssertPreToolUseAllowed();
        Assert.StartsWith("Daily validation found issues:", result.Stderr);
        Assert.Contains("[warning] .claude/settings.json: Claude agents run without the dydo guard", result.Stderr);
    }

    [Fact]
    [Trait("Job", "contract: guard-system-hook.md the validation is a throttled daily job: a second call the same day does not repeat it")]
    public async Task DailyValidation_RunsOncePerDay()
    {
        (await InitProjectAsync("claude")).AssertSuccess();
        File.Delete(Path.Combine(TestDir, ".claude", "settings.json"));

        var first = await GuardWithStdinAsync(ClaudeRead, "--host", "claude");
        var second = await GuardWithStdinAsync(ClaudeRead, "--host", "claude");

        Assert.Contains("Daily validation found issues:", first.Stderr);
        second.AssertPreToolUseAllowed();
        Assert.Equal("", second.Stderr);
    }

    // Run from a nested directory: the validation writes under the project's dydo root, never a
    // dydo folder where it runs, and outside a project, or with a dydo.json it cannot read, none.
    [Theory]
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

    // ---- Calls that once failed the guard open ----

    // Each line made the shell reader throw; the guard's catch-all then allowed the call, and bash
    // runs the backtick substitution, deleting dydo.json.
    [Theory]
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
    [Trait("Job", "trap: DYD-881 the must-allow twin: a fix that refused every here-string backtick would block valid bash")]
    public async Task HereStringClosedBacktick_IsAllowed()
    {
        await InitProjectAsync("none");

        var result = await GuardWithStdinAsync(Bash("cat <<< `echo hi`"));

        Assert.DoesNotContain("internal error", result.Stderr);
        result.AssertPreToolUseAllowed();
    }
}
