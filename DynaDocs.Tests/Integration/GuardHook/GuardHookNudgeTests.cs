namespace DynaDocs.Tests.Integration.GuardHook;

using System.Text.Json.Nodes;
using Dytest.TestTags;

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

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("DR 041 guard-system-nudges.md a notice never blocks, a warn blocks once, a block always blocks")]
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

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md a warn's pass is keyed by the pattern and the command with whitespace runs collapsed, global, and spent on use")]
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
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md every warn on a call is met before it passes; the pass spends them together")]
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
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the retry of one install command let a different install through")]
    [Trait("Job", "trap: DYD-499/DYD-503 the retry of one install command let a different install through")]
    public async Task InstallWarn_ADifferentInstallAfterAWarn_IsWarnedToo()
    {
        await InitProjectAsync("none");

        var decisions = await Decisions("pnpm add left-pad", "pnpm add other", "pnpm add left-pad", "pnpm add other");

        Assert.Equal(["deny", "deny", "allow", "allow"], decisions);
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a hard-blocked call armed or spent the warn on the same call")]
    [Trait("Job", "trap: DYD-386 a hard-blocked call armed or spent the warn on the same call")]
    [InlineData("block nudge", false)]
    [InlineData("block nudge", true)]
    [InlineData("off-limits path", false)]
    [InlineData("off-limits path", true)]
    [InlineData("new-file block", false)]
    [InlineData("new-file block", true)]
    public async Task HardBlock_NeitherArmsNorSpendsTheWarnOnTheSameCall(string block, bool armedBefore)
    {
        await InitProjectAsync("none");
        var (call, refusal, setBlock) = WarnBesideAHardBlock(block);
        setBlock(false);
        if (armedBefore) (await GuardWithStdinAsync(call)).AssertPreToolUseDenied();
        setBlock(true);

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var reason = (await GuardWithStdinAsync(call)).AssertPreToolUseDenied();
            Assert.True(reason.StartsWith(refusal) && !reason.Contains("Warning A"), $"try {attempt}: {reason}");
        }
        setBlock(false);

        Assert.Equal(armedBefore ? "allow" : "deny", Decision(await GuardWithStdinAsync(call)));
    }

    private (string Call, string Refusal, Action<bool> SetBlock) WarnBesideAHardBlock(string block)
    {
        if (block == "new-file block")
        {
            AddNudges(("^tools/", "Warning A", "warn", "new-file"));
            return (Hook("Write", new { file_path = Path.Combine(TestDir, "tools", "x.py"), content = "x" }, cwd: TestDir),
                "BLOCKED: Block G", on => { if (on) AddNudges(("x[.]py", "Block G", "block", "new-file")); else RemoveNudge("x[.]py"); });
        }

        AddNudges(("risky-alpha", "Warning A", "warn", null));
        if (block == "off-limits path")
            return (Bash("risky-alpha; cat .env"), "BLOCKED: Command references off-limits path.",
                on => WriteFile("dydo/files-off-limits.md", on ? "# Files Off-Limits\n\n- .env*\n" : "# Files Off-Limits\n\nNothing listed.\n"));
        return (Bash("risky-alpha risky-gamma"), "BLOCKED: Block G",
            on => { if (on) AddNudges(("risky-gamma", "Block G", "block", null)); else RemoveNudge("risky-gamma"); });
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a nudge fired on launch words inside text a command reads")]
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

    private const string ReviewedBody = "DYD-1\n\n## Independent review\n\nPASS - rubric/type: code\n";
    private const string PlainBody = "DYD-1\n\n## Summary\n";

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md the review-block nudge warns a gh pr create whose body, inline or read from --body-file, has no Independent review (DR 045 §3)")]
    [Trait("Job", "contract: guard-system-nudges.md the review-block nudge warns a gh pr create whose body, inline or read from --body-file, has no Independent review (DR 045 §3)")]
    [InlineData("gh pr create --title t --body 'Summary only'", null, "deny")]
    [InlineData("gh pr create --title t --body '## Independent review'", null, "allow")]
    [InlineData("gh pr create --title t --body-file dydo/agents/body.md", ReviewedBody, "allow")]
    [InlineData("gh pr create --title t --body-file dydo/agents/body.md", PlainBody, "deny")]
    public async Task ReviewBlock_WarnsAPullRequestWithoutAnIndependentReview(string command, string? bodyFile, string decision)
    {
        await InitProjectAsync("none");
        File.AppendAllText(Path.Combine(TestDir, ".gitignore"), "\n/origin.git/\n");
        PushedRepository.Create(TestDir, Path.Combine(TestDir, "origin.git"));
        if (bodyFile != null) WriteFile("dydo/agents/body.md", bodyFile);

        var result = await GuardWithStdinAsync(Bash(command));

        Assert.Equal(decision, Decision(result));
        if (decision == "deny") Assert.StartsWith("BLOCKED: This PR carries no review block.", result.Stderr);
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md the install nudge warns an install or add; restoring locked dependencies never triggers it")]
    [Trait("Job", "contract: guard-system-nudges.md the install nudge warns an install or add; restoring locked dependencies never triggers it")]
    [InlineData("pnpm add left-pad", "deny")]
    [InlineData("sudo apt install jq", "deny")]
    [InlineData("pip install requests", "deny")]
    [InlineData("pnpm install --frozen-lockfile", "allow")]
    [InlineData("npm ci", "allow")]
    [InlineData("dotnet restore", "allow")]
    [InlineData("pnpm -C viewer install --frozen-lockfile --store-dir /tmp/dyd-3270-store", "allow")]
    [InlineData("pnpm install --frozen-lockfile --store-dir=/tmp/s", "allow")]
    [InlineData("pnpm install --frozen-lockfile --store-dir=/tmp/s left-pad", "deny")]
    [InlineData("npm install --cache /tmp/c \"left-pad\"", "deny")]
    [InlineData("pnpm install --frozen-lockfile --store-dir \"/tmp/my store\"", "allow")]
    [InlineData("npm install --cache-min=9999 left-pad", "deny")]
    [InlineData("npm ci --cache /tmp/c", "allow")]
    [InlineData("npm ci left-pad", "deny")]
    [InlineData("python -m pip install --require-hashes -r DynaDocs.Tests/coverage/requirements.lock", "deny")]
    [InlineData("pnpm install --frozen-lockfile --store-dir /tmp/s left-pad", "deny")]
    [InlineData("pip install -r requirements.lock requests", "deny")]
    public async Task InstallNudge_WarnsAnInstall_NotARestore(string command, string decision)
    {
        await InitProjectAsync("none");

        var result = await GuardWithStdinAsync(Bash(command));

        Assert.Equal(decision, Decision(result));
        if (decision == "deny") Assert.StartsWith("BLOCKED: Installing or adding a library or tool needs the user's permission", result.Stderr);
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md the indirect-dydo nudges are severity-pinned blocks a dydo.json cannot delete or downgrade; configuration.md they stay in force whatever new-file nudges a project adds")]
    [Trait("Job", "contract: guard-system-nudges.md the indirect-dydo nudges are severity-pinned blocks a dydo.json cannot delete or downgrade; configuration.md they stay in force whatever new-file nudges a project adds")]
    [InlineData("npx dydo check", "shipped")]
    [InlineData("dotnet dydo check", "deleted")]
    [InlineData("python dydo check", "downgraded")]
    [InlineData("npx dydo check", "shadowed by a new-file entry")]
    public async Task IndirectDydo_IsBlockedOnEveryTry(string command, string config)
    {
        await InitProjectAsync("none");
        var json = JsonNode.Parse(ReadFile("dydo.json"))!.AsObject();
        var nudges = json["nudges"]!.AsArray();
        if (config == "deleted") json["nudges"] = new JsonArray();
        if (config == "downgraded")
            foreach (var nudge in nudges) nudge!["severity"] = "notice";
        if (config == "shadowed by a new-file entry")
        {
            var npx = nudges.Single(n => ((string)n!["message"]!).StartsWith("Don't use npx"))!["pattern"]!.GetValue<string>();
            json["nudges"] = new JsonArray(new JsonObject { ["pattern"] = npx, ["message"] = "file lane", ["severity"] = "notice", ["match"] = "new-file" });
        }
        WriteFile("dydo.json", json.ToJsonString());

        for (var attempt = 1; attempt <= 2; attempt++)
            Assert.Contains("it's already on your PATH", (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseDenied());
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("troubleshooting.md dydo is called from PATH, never wrapped in dotnet run; guard-system-nudges.md the indirect-dydo nudges block a wrapped dydo, not the wrapper running anything else")]
    [Trait("Job", "contract: troubleshooting.md dydo is called from PATH, never wrapped in dotnet run; guard-system-nudges.md the indirect-dydo nudges block a wrapped dydo, not the wrapper running anything else")]
    [InlineData("dotnet run", "allow")]
    [InlineData("dotnet run -- --help", "allow")]
    [InlineData("dotnet run -- serve --port 8080", "allow")]
    [InlineData("dotnet run --project SomeApp", "allow")]
    [InlineData("dotnet run -- validate", "deny")]
    public async Task DotnetRun_IsBlockedOnlyWhenItRunsDydo(string command, string decision)
    {
        await InitProjectAsync("none");

        var result = await GuardWithStdinAsync(Bash(command));

        Assert.Equal(decision, Decision(result));
        if (decision == "deny") Assert.Contains("it's already on your PATH", result.Stderr);
    }

    [Theory]
    [Feature("dydo.guard"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md an executing dydo mode set is warned once per command, on every host, together with every other warn on the call")]
    [Trait("Job", "contract: guard-system-nudges.md an executing dydo mode set is warned once per command, on every host, together with every other warn on the call")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ModeSet_IsWarnedOncePerCommand(bool configuredWarn)
    {
        await InitProjectAsync("none");
        string[] warnings = configuredWarn
            ? ["BLOCKED: dydo mode set changes the mode of every agent on this machine.", "BLOCKED: Mind the mode."]
            : ["BLOCKED: dydo mode set changes the mode of every agent on this machine."];
        if (configuredWarn) AddNudges(("mode set", "Mind the mode.", "warn", null));

        var first = (await GuardWithStdinAsync(Bash("dydo mode set overnight on"))).AssertPreToolUseDenied();
        var rest = await Decisions("dydo mode set overnight on", "dydo mode set overnight off");

        var blocked = first.Split('\n').Where(line => line.StartsWith("BLOCKED: ")).ToList();
        Assert.True(blocked.Count == warnings.Length && warnings.All(w => blocked.Any(line => line.StartsWith(w))), first);
        Assert.Equal(["allow", "deny"], rest);
    }
}
