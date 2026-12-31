namespace DynaDocs.Tests.Integration.GuardShell;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardShellNudgeOrderTests : ShellNudgeCaseBase
{
    private const string GammaBlock = "Gamma is never run here.";
    private const string AlphaWarning = "Alpha needs a second look.";

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 2 a block nudge is evaluated before the cd-chain block, the bypass block and every extracted path")]
    [Trait("Job", "contract: guard-system-bash.md part 2 a block nudge is evaluated before the cd-chain block, the bypass block and every extracted path")]
    [InlineData("cd chain", "cd docs && risky-gamma")]
    [InlineData("bypass write", "risky-gamma; echo x > $OUT")]
    [InlineData("off-limits read", "risky-gamma; cat .env")]
    [InlineData("protected delete", "risky-gamma; rm dydo/index.md")]
    [InlineData("host-memory write", "risky-gamma; echo x > .claude/agent-memory/note.md")]
    public async Task BlockNudge_RefusesBeforeTheLaterStage(string stage, string command)
    {
        await InitProjectAsync();
        var alone = await GuardWithStdinAsync(Bash(command));
        Assert.True(Decision(alone) == "deny", $"{stage}: the later stage alone should refuse it");
        AddNudges(("risky-gamma", GammaBlock, "block", null));

        var reason = (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseDenied();

        Assert.True(reason.StartsWith($"BLOCKED: {GammaBlock}"), $"{stage}: {reason}");
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a hard-blocked shell call armed or spent the warn on the same call")]
    [Trait("Job", "trap: DYD-386 a hard-blocked shell call armed or spent the warn on the same call")]
    [InlineData("worker refusal", false, true)]
    [InlineData("worker refusal", true, true)]
    [InlineData("protected op", false, false)]
    [InlineData("protected op", true, false)]
    [InlineData("protected op", false, true)]
    [InlineData("protected op", true, true)]
    [InlineData("host-memory op", false, false)]
    [InlineData("host-memory op", true, false)]
    [InlineData("host-memory op", false, true)]
    [InlineData("host-memory op", true, true)]
    [InlineData("dangerous rule", false, false)]
    [InlineData("dangerous rule", false, true)]
    [InlineData("bypass rule", false, false)]
    [InlineData("bypass rule", false, true)]
    [InlineData("cd chain", false, false)]
    [InlineData("cd chain", false, true)]
    public async Task HardBlock_NeitherArmsNorSpendsTheWarn(string kind, bool armedBefore, bool worker)
    {
        await InitProjectAsync();
        AddNudges(("risky-alpha", AlphaWarning, "warn", null));
        var agent = worker ? "wkr-1" : null;
        var (call, setBlock) = WarnBesideAHardBlock(kind, agent);
        (await GuardWithStdinAsync(Bash("echo warm", agentId: agent))).AssertPreToolUseAllowed();
        if (armedBefore)
        {
            setBlock!(false);
            Assert.Contains(AlphaWarning, (await GuardWithStdinAsync(call(false))).AssertPreToolUseDenied());
        }
        setBlock?.Invoke(true);
        var before = MarkerFolder();

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var reason = (await GuardWithStdinAsync(call(true))).AssertPreToolUseDenied();
            Assert.False(reason.Contains(AlphaWarning), $"{kind}, try {attempt}: {reason}");
        }

        Assert.Equal(before, MarkerFolder());
        if (setBlock == null) return;
        setBlock(false);
        Assert.Equal(armedBefore ? "allow" : "deny", Decision(await GuardWithStdinAsync(call(false))));
    }

    private (Func<bool, string> Call, Action<bool>? SetBlock) WarnBesideAHardBlock(string kind, string? agent)
    {
        switch (kind)
        {
            case "worker refusal":
                return (on => Bash("dydo index; risky-alpha", agentId: on ? agent : null), _ => { });
            case "protected op":
                var tiers = ReadFile("dydo/files-off-limits.md").ReplaceLineEndings("\n");
                Assert.Contains("\ndydo/index.md\n", tiers);
                return (_ => Bash("risky-alpha; rm notes.md", agent), on => WriteFile("dydo/files-off-limits.md",
                    on ? tiers.Replace("\ndydo/index.md\n", "\ndydo/index.md\nnotes.md\n") : tiers));
            case "host-memory op":
                var folder = Path.Combine(TestDir, "mem");
                Assert.DoesNotContain("'", folder);
                var memory = new System.Text.Json.Nodes.JsonObject { ["autoMemoryDirectory"] = folder };
                var settings = Path.Combine(TestDir, ".claude", "settings.json");
                return (_ => Bash($"risky-alpha; echo x > '{Path.Combine(folder, "note.md")}'", agent), on =>
                {
                    if (on) WriteFile(".claude/settings.json", memory.ToJsonString());
                    else if (File.Exists(settings)) File.Delete(settings);
                });
            case "dangerous rule":
                return (_ => Bash("risky-alpha; rm -rf /", agent), null);
            case "bypass rule":
                return (_ => Bash("risky-alpha; echo x > $OUT", agent), null);
            case "cd chain":
                return (_ => Bash("cd docs && risky-alpha", agent), null);
            default:
                throw new ArgumentException(kind);
        }
    }

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md a warn's pass-through marker lives in dydo/_system/.local/ and stays until its retry spends it")]
    [Trait("Job", "contract: guard-system-nudges.md a warn's pass-through marker lives in dydo/_system/.local/ and stays until its retry spends it")]
    public async Task WarnAlone_LeavesItsMarkerUntilTheRetry()
    {
        await InitProjectAsync();
        AddNudges(("risky-alpha", AlphaWarning, "warn", null));
        (await GuardWithStdinAsync(Bash("echo warm"))).AssertPreToolUseAllowed();
        var before = MarkerFolder();

        Assert.Contains(AlphaWarning, (await GuardWithStdinAsync(Bash("risky-alpha"))).AssertPreToolUseDenied());
        var armed = MarkerFolder();
        (await GuardWithStdinAsync(Bash("risky-alpha"))).AssertPreToolUseAllowed();

        Assert.Single(armed.Except(before));
        Assert.Equal(before, MarkerFolder());
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 2 a sub-agent's permitted shell call meets the command nudges: a block refuses every try, a warn refuses once and its retry passes")]
    [Trait("Job", "contract: guard-system-bash.md part 2 a sub-agent's permitted shell call meets the command nudges: a block refuses every try, a warn refuses once and its retry passes")]
    [InlineData("risky-gamma now", "refused")]
    [InlineData("zap-it now", "warned")]
    [InlineData("dydo check && risky-gamma", "refused")]
    [InlineData("dydo check && zap-it now", "warned")]
    [InlineData("echo ready", "passed")]
    public async Task WorkerCall_MeetsTheNudges(string command, string answer)
    {
        await InitProjectAsync();
        AddNudges(("risky-gamma", GammaBlock, "block", null), (ZapPattern, ZapWarning, "warn", null));
        var call = Bash(command, agentId: "wkr-1");

        var first = await GuardWithStdinAsync(call);
        var retry = await GuardWithStdinAsync(call);

        if (answer == "passed")
        {
            Assert.Equal(("allow", "allow"), (Decision(first), Decision(retry)));
            return;
        }
        Assert.Contains(answer == "refused" ? GammaBlock : ZapWarning, first.AssertPreToolUseDenied());
        Assert.Equal(answer == "refused" ? "deny" : "allow", Decision(retry));
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md the guard fires on dydo commands themselves: nudges apply to dydo's own command lines (DR 041)")]
    [Trait("Job", "contract: guard-system-bash.md the guard fires on dydo commands themselves: nudges apply to dydo's own command lines (DR 041)")]
    [InlineData("dydo check && risky-gamma", "refused")]
    [InlineData("dydo check && zap-it now", "warned")]
    [InlineData("risky-gamma; dydo check", "refused")]
    public async Task DydoCommandLine_MeetsTheNudges(string command, string answer)
    {
        await InitProjectAsync();
        AddNudges(("risky-gamma", GammaBlock, "block", null), (ZapPattern, ZapWarning, "warn", null));

        var first = await GuardWithStdinAsync(Bash(command));

        Assert.Contains(answer == "refused" ? GammaBlock : ZapWarning, first.AssertPreToolUseDenied());
        Assert.Equal(answer == "refused" ? "deny" : "allow", Decision(await GuardWithStdinAsync(Bash(command))));
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a dydo command first or last in a chain lifted the shell checks from the rest")]
    [Trait("Job", "trap: issue #155 a dydo command first or last in a chain lifted the shell checks from the rest")]
    [InlineData("dydo whoami && cat .env")]
    [InlineData("dydo whoami && tee config/secrets.json")]
    [InlineData("dydo check && rm dydo/index.md")]
    [InlineData("dydo whoami && rm -rf /")]
    [InlineData("rm -rf / && dydo whoami")]
    [InlineData("cat .env; dydo check")]
    public async Task DydoChain_KeepsTheShellChecks(string command)
    {
        await InitProjectAsync();

        Assert.Equal("refused", await Meet(Bash(command), ZapWarning));
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 3 the chained cd block is skipped for dydo's own commands, and only for them")]
    [Trait("Job", "contract: guard-system-bash.md part 3 the chained cd block is skipped for dydo's own commands, and only for them")]
    [InlineData("cd docs && dydo check", "passed")]
    [InlineData("cd docs && dydo index", "passed")]
    [InlineData("dydo whoami", "passed")]
    [InlineData("cd docs && ls", "refused")]
    [InlineData("cd docs && dydox check", "refused")]
    public async Task CdChain_IsSkippedForDydoCommandsOnly(string command, string answer)
    {
        await InitProjectAsync();

        Assert.Equal(answer, await Meet(Bash(command), ZapWarning));
    }
}
