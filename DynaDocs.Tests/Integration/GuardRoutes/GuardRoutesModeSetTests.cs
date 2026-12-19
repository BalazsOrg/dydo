namespace DynaDocs.Tests.Integration.GuardRoutes;

/// <summary>
/// The mode-set reminder (dydo/understand/guard-system-nudges.md): an executing <c>dydo mode set</c>
/// meets a built-in warning on every host; the first try stops, the same command's retry passes; the
/// key is the full command with whitespace runs normalized; hard blocks run first and leave warning
/// markers intact. DYD-1734's <c>GuardHookNudgeTests.ModeSet_IsWarnedOncePerCommand</c> keeps the
/// opposite transition and a configured warn beside the reminder; these rows do not repeat them.
/// </summary>
[Collection("Integration")]
public sealed class GuardRoutesModeSetTests : GuardRoutesL6CaseBase
{
    private const string Set = "dydo mode set overnight on";

    // The reminder's words, as the spec gives them.
    private const string Reminder = "the chief of staff readying overnight mode or ending it; otherwise stop";

    private const string WarnMessage = "Warn on every command.";
    private const string BlockMessage = "Custom block nudge.";

    // ---- R45: once per command, on every host ----

    public static TheoryData<string, string> EveryHost => Cross(ShellLanes, Set);

    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md an executing dydo mode set is warned on every host: the first try stops with the reminder, the same command's retry passes")]
    [MemberData(nameof(EveryHost))]
    public async Task ModeSet_StopsTheFirstTry_AndPassesTheRetry_OnEveryHost(string lane, string command)
    {
        await InitProjectAsync();

        var first = await Shell(lane, command);
        var retry = await Shell(lane, command);

        Assert.Contains(Reminder, first.AssertPreToolUseDenied());
        retry.AssertPreToolUseAllowed();
    }

    // One sequence, each step against what the earlier ones armed or spent. A command that only adds
    // to the line, or the opposite transition, is its own key; a respelling with other whitespace
    // runs is the same command, so its retry passes; once spent, the next try stops again.
    [Fact]
    [Trait("Job", "contract: guard-system-nudges.md the full command is keyed with whitespace runs normalized, so the opposite transition and other commands each receive their own warning")]
    public async Task ModeSetKey_IsTheFullCommand_WithWhitespaceRunsNormalized()
    {
        await InitProjectAsync();
        string[] steps =
        [
            Set, "dydo mode set overnight off", Set + "; echo done",
            "dydo  mode\tset overnight   on", "dydo mode set overnight off", Set + "; echo done", Set,
        ];

        var decisions = new List<string>();
        foreach (var step in steps)
            decisions.Add(Decision(await Shell("codex-shell", step)));

        Assert.Equal(["deny", "deny", "deny", "allow", "allow", "allow", "deny"], decisions);
    }

    [Fact]
    [Trait("Job", "contract: guard-system-nudges.md the mode-set warning is built in, so a dydo.json nudge on the same command cannot downgrade it")]
    public async Task ModeSet_ANoticeNudgeOnTheSameCommand_CannotDowngradeTheReminder()
    {
        await InitProjectAsync();
        AddNudges((@"dydo\s+mode\s+set", "fine", "notice", null));

        Assert.Contains(Reminder, (await Shell("claude-bash", Set)).AssertPreToolUseDenied());
    }

    // ---- R46: only an executing mode set ----

    // machine-mode.feature's table (Claude Code's Bash tool), then PowerShell's own spellings.
    public static TheoryData<string, string> ExecutingForms => new()
    {
        { "claude-bash", "dydo mode \"set\" overnight on" },
        { "claude-bash", "dydo 'mode' set overnight on" },
        { "claude-bash", "\"dydo\" mode set overnight on" },
        { "claude-bash", "d\"y\"do mode set overnight on" },
        { "claude-bash", "\"C:/tools/dydo.exe\" mode set overnight on" },
        { "claude-bash", "& \"dydo\" mode set overnight on" },
        { "claude-bash", "dotnet bin/Release/net10.0/dydo.dll mode set overnight on" },
        { "claude-bash", "dotnet run -- mode set overnight on" },
        { "claude-bash", "git status && dydo mode set overnight on" },
        { "claude-bash", "git status; \"dydo\" mode set overnight on" },
        { "claude-bash", "cmd /c \"dydo mode set overnight on\"" },
        { "claude-bash", "Start-Process dydo -ArgumentList \"mode\", \"set\", \"overnight\", \"on\"" },
        { "claude-bash", "env -i dydo mode set overnight on" },
        { "claude-bash", "& \"C:/Program Files/dydo.exe\" mode set overnight on" },
        { "claude-bash", "pwsh -NoProfile -Command \"& dydo mode set overnight on\"" },
        { "claude-bash", "bash -c 'cd /tmp && dydo mode set overnight on'" },
        { "claude-bash", "DYDO.EXE mode set overnight on" },
        { "claude-bash", "echo $(dydo mode set overnight on)" },
        // A line the reader cannot finish (an unbalanced quote) matches as its text does.
        { "claude-bash", "dydo mode set \"overnight on" },
        { "claude-powershell", @"C:\tools\dydo.exe mode set overnight on" },
        { "claude-powershell", @".\dydo.ps1 mode set overnight on" },
        { "claude-powershell", "Write-Output (dydo mode set overnight on)" },
        { "claude-powershell", "iex -Command 'dydo mode set overnight on'" },
        { "claude-powershell", "<# note\ndydo mode set overnight on" },
    };

    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md a quoted, pathed or indirect mode set is an executing mode set and meets the reminder once (cut from machine-mode.feature)")]
    [MemberData(nameof(ExecutingForms))]
    public async Task ExecutingForm_MeetsTheReminderOnce(string lane, string command)
    {
        await InitProjectAsync();

        Assert.Contains(Reminder, (await Shell(lane, command)).AssertPreToolUseDenied());
        (await Shell(lane, command)).AssertPreToolUseAllowed();
    }

    public static TheoryData<string, string> Mentions => new()
    {
        { "claude-bash", "git commit -m \"docs: explain dydo mode set overnight on\"" },
        { "claude-bash", "gh issue comment 12 --body \"run dydo mode set overnight off\"" },
        { "claude-bash", "echo dydo mode set overnight on" },
        { "claude-bash", "git commit -m \"fix guard; dydo mode set must ask\"" },
        { "claude-bash", "gh pr comment 12 --body \"Tests pass; dydo mode set now asks\"" },
        { "claude-bash", "dydo mode show" },
        { "claude-bash", "grep -rn 'dydo mode set' Commands | head" },
        { "claude-bash", "cat <<'EOF'\n$(dydo mode set overnight on)\nEOF" },
        { "claude-bash", "dotnet run --project examples/OtherCli -- mode set dark on" },
        { "claude-powershell", "git commit -m \"fix `\"mode`\"; dydo mode set now asks\"" },
        { "claude-powershell", "<#\ndydo mode set overnight on\n#>\ngit status" },
    };

    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md only an executing dydo mode set meets the reminder; a mention, quoted data or another program's run passes (cut from machine-mode.feature)")]
    [MemberData(nameof(Mentions))]
    public async Task Mention_PassesUntouched(string lane, string command)
    {
        await InitProjectAsync();

        (await Shell(lane, command)).AssertPreToolUseAllowed();
    }

    // Codex runs the user's shell off Windows (bash here, SHELL pinned) and PowerShell on Windows:
    // the backtick-escaped quote is PowerShell's, so bash reads the mode set as running.
    [Fact]
    [Trait("Job", "contract: guard-system-nudges.md the mode set is read as the shell that runs it; a Codex call runs PowerShell on Windows and the user's shell elsewhere")]
    public async Task CodexCall_IsReadInTheShellCodexRuns()
    {
        await InitProjectAsync();

        var result = await Shell("codex-bash", "git commit -m \"fix `\"mode`\"; dydo mode set now asks\"");

        Assert.Equal(OperatingSystem.IsWindows() ? "allow" : "deny", Decision(result));
    }

    // ---- R47: hard blocks first, warning markers intact ----

    // Carried in from DYD-1734 (GuardWarnOrderTests.ModeSet_WithAHardBlock_NeitherArmsNorSpendsAnyWarn),
    // with permission_mode, which decides nothing. The markers are read through the boundary: the
    // hard block is lifted after the blocked tries, and the next try shows whether the reminder and
    // the configured warn were armed (it passes) or not (it stops with both). Each kind of hard block
    // is lifted the way a project would: the off-limits line removed, the block nudge deleted, the
    // call made at the top level.
    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md hard blocks run first and leave warning markers intact; trap: DYD-386 a hard-blocked call armed or spent a warn's once-only marker")]
    [InlineData("off-limits", false, "default")]
    [InlineData("off-limits", true, "dontAsk")]
    [InlineData("block nudge", false, "bypassPermissions")]
    [InlineData("block nudge", true, "acceptEdits")]
    [InlineData("worker refusal", false, "default")]
    [InlineData("worker refusal", true, "dontAsk")]
    public async Task ModeSet_WithAHardBlock_NeitherArmsNorSpendsAnyWarn(string block, bool armedBefore, string permissionMode)
    {
        await InitProjectAsync();
        AddNudges((".+", WarnMessage, "warn", null), ("risky-gamma", BlockMessage, "block", null));
        var (command, refusal, agent) = block switch
        {
            "off-limits" => (Set + " && cat .env", "BLOCKED: Command references off-limits path.", null),
            "block nudge" => (Set + " && risky-gamma --now", "BLOCKED: " + BlockMessage, null),
            _ => (Set + " && dydo init", "BLOCKED: Sub-agents may run only these dydo commands", SubAgent),
        };
        var offLimits = Path.Combine(DydoDir, "files-off-limits.md");
        var blocking = File.ReadAllText(offLimits).ReplaceLineEndings("\n");
        Assert.Contains("\n.env*\n", blocking);
        Task<CommandResult> Lifted()
        {
            File.WriteAllText(offLimits, blocking.Replace("\n.env*\n", "\n# lifted\n"));
            RemoveNudge("risky-gamma");
            return Shell("claude-bash", command, permissionMode: permissionMode);
        }
        void Restore()
        {
            File.WriteAllText(offLimits, blocking);
            AddNudges(("risky-gamma", BlockMessage, "block", null));
        }
        if (armedBefore)
        {
            var arming = (await Lifted()).AssertPreToolUseDenied();
            Assert.True(arming.Contains(Reminder) && arming.Contains(WarnMessage), arming);
            Restore();
        }

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var reason = (await Shell("claude-bash", command, agent, permissionMode)).AssertPreToolUseDenied();
            Assert.True(reason.Contains(refusal) && !reason.Contains(Reminder) && !reason.Contains(WarnMessage), $"try {attempt}: {reason}");
        }
        var after = await Lifted();

        if (armedBefore)
        {
            after.AssertPreToolUseAllowed();
            return;
        }
        var warned = after.AssertPreToolUseDenied();
        Assert.True(warned.Contains(Reminder) && warned.Contains(WarnMessage), warned);
    }

    // ---- R48: a sub-agent's mode set ----

    [Theory]
    [Trait("Job", "contract: guard-system-nudges.md, guard-system-hook.md a sub-agent's mode set meets the same reminder and retry (cut from machine-mode.feature)")]
    [InlineData("claude-bash")]
    [InlineData("codex-shell")]
    [InlineData("codex-exec")]
    public async Task SubAgentModeSet_MeetsTheSameReminderAndRetry(string lane)
    {
        await InitProjectAsync();

        var first = await Shell(lane, Set, SubAgent);
        var retry = await Shell(lane, Set, SubAgent);

        Assert.Contains(Reminder, first.AssertPreToolUseDenied());
        retry.AssertPreToolUseAllowed();
    }
}
