namespace DynaDocs.Tests.Integration.GuardShell;

/// <summary>
/// Where command nudges sit among the shell checks (dydo/understand/guard-system-bash.md parts 2-5
/// and its dydo-command paragraph; guard-system-nudges.md): a block nudge refuses before any path is
/// extracted, a hard block wins over a warn without arming or spending it, and dydo's own command
/// lines meet every check but the cd coaching.
/// </summary>
[Collection("Integration")]
public sealed class GuardShellNudgeOrderTests : ShellNudgeCaseBase
{
    private const string GammaBlock = "Gamma is never run here.";
    private const string AlphaWarning = "Alpha needs a second look.";

    // The later stage each row also meets: run alone, its command is refused by that stage.
    [Theory]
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

    // Every try is refused by the hard block alone, and the marker folder gains nothing. Where the
    // block can be switched off, the warn then keeps the state it had: an armed warn passes, an
    // unarmed one warns. The kinds DYD-1734's kept rows already cover (a block nudge, the off-limits
    // tier, a new-file block) are not repeated. A worker row sends every call with agent_id, so the
    // sub-agent lane meets the same order; the worker refusal is that lane's own kind.
    [Theory]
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

    // The call for each kind, given whether its hard block is on, and the switch for that block
    // where one exists without changing the command the warn's pass is keyed by. Every call but the
    // worker refusal's carries agent.
    private (Func<bool, string> Call, Action<bool>? SetBlock) WarnBesideAHardBlock(string kind, string? agent)
    {
        switch (kind)
        {
            case "worker refusal":
                // A sub-agent may not run dydo index; the top-level session may.
                return (on => Bash("dydo index; risky-alpha", agentId: on ? agent : null), _ => { });
            case "protected op":
                var tiers = ReadFile("dydo/files-off-limits.md");
                Assert.Contains("\ndydo/index.md\n", tiers);
                return (_ => Bash("risky-alpha; rm notes.md", agent), on => WriteFile("dydo/files-off-limits.md",
                    on ? tiers.Replace("\ndydo/index.md\n", "\ndydo/index.md\nnotes.md\n") : tiers));
            case "host-memory op":
                // The project's settings name mem as the autoMemoryDirectory (DR 055). The write
                // names it by its absolute path, single-quoted, as the settings do; a temp root with an
                // apostrophe in it is double-quoted instead, so the path stays one word (DYD-3513).
                var folder = Path.Combine(TestDir, "mem");
                var target = QuotedForBash(Path.Combine(folder, "note.md"));
                var memory = new System.Text.Json.Nodes.JsonObject { ["autoMemoryDirectory"] = folder };
                var settings = Path.Combine(TestDir, ".claude", "settings.json");
                return (_ => Bash($"risky-alpha; echo x > {target}", agent), on =>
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

    // One bash word for a fixture path: single quotes, or double quotes when the path holds an
    // apostrophe and nothing bash would read inside double quotes.
    private static string QuotedForBash(string path)
    {
        if (!path.Contains('\''))
            return $"'{path}'";
        Assert.True(path.IndexOfAny(['"', '$', '`', '\\']) < 0, $"the temp root holds both quote kinds' specials: {path}");
        return $"\"{path}\"";
    }

    // The folder the hard-block rows watch: a warn met alone leaves its marker there, and the retry
    // that passes spends it.
    [Fact]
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

    // A sub-agent's call that no hard block refuses, a dydo command it may run included, meets the
    // command nudges exactly as a top-level call does. Every call carries agent_id.
    [Theory]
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

    // ---- dydo's own command lines ----

    [Theory]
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

    // Only the cd coaching is skipped for a dydo command; the same chain to any other command is
    // coached, and a bare dydo command passes.
    [Theory]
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
