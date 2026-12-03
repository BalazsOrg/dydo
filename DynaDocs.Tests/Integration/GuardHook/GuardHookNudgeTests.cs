namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json.Nodes;

/// <summary>
/// Command nudges at the hook: the three severities, the warn's once-only pass, and the nudges dydo
/// ships (dydo/understand/guard-system-nudges.md, DR 041).
/// </summary>
[Collection("Integration")]
public sealed class GuardHookNudgeTests : GuardHookCaseBase
{
    private async Task<List<string>> Decisions(params string[] commands)
    {
        var decisions = new List<string>();
        foreach (var command in commands)
            decisions.Add(Decision(await GuardWithStdinAsync(Bash(command))));
        return decisions;
    }

    // ---- Severities ----

    [Theory]
    [Trait("Job", "contract: DR 041 guard-system-nudges.md a notice never blocks, a warn blocks once, a block always blocks")]
    [InlineData("notice", "allow,allow,allow", "NOTICE: Mind the risk.")]
    [InlineData("warn", "deny,allow,deny", "BLOCKED: Mind the risk.")]
    [InlineData("block", "deny,deny,deny", "BLOCKED: Mind the risk.")]
    public async Task NudgeSeverity_DecidesEveryTry(string severity, string decisions, string firstLine)
    {
        await InitProjectAsync("none");
        AddNudges(("risky-command", "Mind the risk.", severity, null));

        var first = await GuardWithStdinAsync(Bash("risky-command --now"));
        var rest = await Decisions("risky-command --now", "risky-command --now");

        Assert.StartsWith(firstLine, first.Stderr);
        Assert.Equal(decisions, string.Join(",", rest.Prepend(Decision(first))));
    }

    // ---- The warn's pass ----

    // The retry comes from another session: the pass is global. A pass the retry used is spent, so the
    // first command meets the warn again; a retry that did not pass left the first command's pass alone.
    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md a warn's pass is keyed by the pattern and the command with whitespace runs collapsed, global, and spent on use")]
    [InlineData("risky  add   left-pad", true)]
    [InlineData("  risky add\tleft-pad\r\n", true)]
    [InlineData("risky add Left-Pad", false)]
    [InlineData("risky add left-pad2", false)]
    public async Task WarnRetry_PassesOnlyTheSameCommand_UpToWhitespace(string retry, bool passes)
    {
        await InitProjectAsync("none");
        AddNudges(("risky", "Mind the risk.", "warn", null));

        (await GuardWithStdinAsync(Bash("risky add left-pad", sessionId: "session-a"))).AssertPreToolUseDenied();
        var second = Decision(await GuardWithStdinAsync(Bash(retry, sessionId: "session-b")));
        var third = Decision(await GuardWithStdinAsync(Bash("risky add left-pad", sessionId: "session-a")));

        Assert.Equal(passes ? ("allow", "deny") : ("deny", "allow"), (second, third));
    }

    [Fact]
    [Trait("Job", "contract: guard-system-nudges.md every warn on a call is met before it passes; the pass spends them together")]
    public async Task TwoWarnsOnOneCall_PassTogether_AndSpendTogether()
    {
        await InitProjectAsync("none");
        AddNudges(("risky-alpha", "Warning A", "warn", null), ("risky-beta", "Warning B", "warn", null));

        var first = (await GuardWithStdinAsync(Bash("risky-alpha risky-beta"))).AssertPreToolUseDenied();

        Assert.Contains("BLOCKED: Warning A", first);
        Assert.Contains("BLOCKED: Warning B", first);
        Assert.Equal(["allow", "deny"], await Decisions("risky-alpha risky-beta", "risky-alpha risky-beta"));
    }

    [Fact]
    [Trait("Job", "trap: DYD-499/DYD-503 the retry of one install command let a different install through")]
    public async Task InstallWarn_ADifferentInstallAfterAWarn_IsWarnedToo()
    {
        await InitProjectAsync("none");

        var decisions = await Decisions("pnpm add left-pad", "pnpm add other", "pnpm add left-pad", "pnpm add other");

        Assert.Equal(["deny", "deny", "allow", "allow"], decisions);
    }

    // A hard block on the call refuses every try with its own text, and the warn on the same call
    // keeps the state it had: once the block is gone, an armed warn passes and an unarmed one warns.
    [Theory]
    [Trait("Job", "trap: DYD-386 a hard-blocked call armed or spent the warn on the same call")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HardBlock_NeitherArmsNorSpendsTheWarnOnTheSameCall(bool armedBefore)
    {
        await InitProjectAsync("none");
        AddNudges(("risky-alpha", "Warning A", "warn", null));
        const string command = "risky-alpha risky-gamma";
        if (armedBefore) (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseDenied();
        AddNudges(("risky-gamma", "Block G", "block", null));

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var reason = (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseDenied();
            Assert.True(reason.StartsWith("BLOCKED: Block G") && !reason.Contains("Warning A"), $"try {attempt}: {reason}");
        }
        RemoveNudge("risky-gamma");

        Assert.Equal(armedBefore ? "allow" : "deny", Decision(await GuardWithStdinAsync(Bash(command))));
    }

    // LC's own dydo.json nudges, which the GS-03 retro's refusals came from (LC master fe021e2e).
    [Theory]
    [Trait("Job", "trap: DYD-406 GS-03 a nudge fired on launch words inside text a command reads")]
    [InlineData("Bash", "echo ready # then; dotnet test", "allow")]
    [InlineData("Bash", "cat > notes.md <<'EOF'\nrun it | dotnet test\nEOF", "allow")]
    [InlineData("PowerShell", "Write-Output @'\nthen; npm install\n'@", "allow")]
    [InlineData("PowerShell", GuardRetroCommands.Gs03RgPattern, "allow")]
    [InlineData("Bash", "git status; dotnet test --no-build", "deny")]
    public async Task LaunchWordsInTextACommandReads_MeetNoNudge(string tool, string command, string decision)
    {
        await InitProjectAsync("none");
        AddNudges(
            (@"(?:^|[;&|]\s*)dotnet\s+test\b(.*)", "Use the one test command instead.", "warn", null),
            (@"(?:^|[;&|]\s*)cs2ts\b(.*)", "Use the wrapper script instead.", "warn", null),
            (@"(?:^|[;&|]\s*)npm\s+(.*)", "Use pnpm, not npm. Try: pnpm $1", "warn", null));

        Assert.Equal(decision, Decision(await GuardWithStdinAsync(Hook(tool, new { command }))));
    }

    // ---- Shipped nudges ----

    private const string ReviewedBody = "DYD-1\n\n## Independent review\n\nPASS - rubric/type: code\n";
    private const string PlainBody = "DYD-1\n\n## Summary\n";

    // A body file is read only inside the call directory's git tree, so those rows run in a clean,
    // pushed checkout the PR-ready check passes.
    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md the review-block nudge warns a gh pr create whose body, inline or read from --body-file, has no Independent review (DR 045 §3)")]
    [InlineData("gh pr create --title t --body 'Summary only'", null, "deny")]
    [InlineData("gh pr create --title t --body '## Independent review'", null, "allow")]
    [InlineData("gh pr create --title t --body-file dydo/agents/body.md", ReviewedBody, "allow")]
    [InlineData("gh pr create --title t --body-file dydo/agents/body.md", PlainBody, "deny")]
    public async Task ReviewBlock_WarnsAPullRequestWithoutAnIndependentReview(string command, string? bodyFile, string decision)
    {
        await InitProjectAsync("none");
        if (bodyFile != null)
        {
            File.AppendAllText(Path.Combine(TestDir, ".gitignore"), "\n/origin.git/\n");
            PushedRepository.Create(TestDir, Path.Combine(TestDir, "origin.git"));
            WriteFile("dydo/agents/body.md", bodyFile);
        }

        var result = await GuardWithStdinAsync(Bash(command));

        Assert.Equal(decision, Decision(result));
        if (decision == "deny") Assert.StartsWith("BLOCKED: This PR carries no review block.", result.Stderr);
    }

    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md the install nudge warns an install or add; restoring locked dependencies never triggers it")]
    [InlineData("pnpm add left-pad", "deny")]
    [InlineData("sudo apt install jq", "deny")]
    [InlineData("pip install requests", "deny")]
    [InlineData("pnpm install --frozen-lockfile", "allow")]
    [InlineData("npm ci", "allow")]
    [InlineData("dotnet restore", "allow")]
    public async Task InstallNudge_WarnsAnInstall_NotARestore(string command, string decision)
    {
        await InitProjectAsync("none");

        var result = await GuardWithStdinAsync(Bash(command));

        Assert.Equal(decision, Decision(result));
        if (decision == "deny") Assert.StartsWith("BLOCKED: Installing or adding a library or tool needs the user's permission", result.Stderr);
    }

    // Severity-pinned: a dydo.json that deleted or downgraded the shipped block still meets it.
    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md the indirect-dydo nudges are severity-pinned blocks a dydo.json cannot delete or downgrade")]
    [InlineData("npx dydo check", "shipped")]
    [InlineData("dotnet dydo check", "deleted")]
    [InlineData("python dydo check", "downgraded")]
    public async Task IndirectDydo_IsBlockedOnEveryTry(string command, string config)
    {
        await InitProjectAsync("none");
        var json = JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        if (config == "deleted") json["nudges"] = new JsonArray();
        if (config == "downgraded")
            foreach (var nudge in json["nudges"]!.AsArray()) nudge!["severity"] = "notice";
        WriteFile("dydo.json", json.ToJsonString());

        for (var attempt = 1; attempt <= 2; attempt++)
            Assert.Contains("it's already on your PATH", (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseDenied());
    }

    // The opposite transition is a different command, so it meets its own warning.
    [Fact]
    [Trait("Job", "contract: guard-system-nudges.md an executing dydo mode set is warned once per command, on every host")]
    public async Task ModeSet_IsWarnedOncePerCommand()
    {
        await InitProjectAsync("none");

        var first = (await GuardWithStdinAsync(Bash("dydo mode set overnight on"))).AssertPreToolUseDenied();
        var rest = await Decisions("dydo mode set overnight on", "dydo mode set overnight off");

        Assert.StartsWith("BLOCKED: dydo mode set changes the mode of every agent on this machine.", first);
        Assert.Equal(["allow", "deny"], rest);
    }
}
