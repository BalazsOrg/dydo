namespace DynaDocs.Tests.Integration.GuardShell;

/// <summary>
/// Which reading a call gets: both readings for literal data whatever shell the call declares, an
/// unknown shell read both ways, Codex's shell tools reaching the shell guard at all, Claude Code's
/// <c>--host claude</c> Bash call read as bash, and bash's backslash-CRLF residual
/// (dydo/understand/guard-system-bash.md part 4 and "PowerShell's reading"; issue #295; the
/// DYD-1734 Q11 ruling).
/// </summary>
[Collection("Integration")]
public sealed class GuardShellDialectTests : ShellReadingCaseBase
{
    // Codex's shell tool names, one per mode. A Codex Bash call carries a turn_id.
    private static readonly string[] CodexShellTools = ["shell_command", "exec", "local_shell", "unified_exec", "Bash"];

    public static TheoryData<string> CodexTools() => [.. CodexShellTools];

    // Each line pairs its quotes in one shell only: the typographic quotes in pwsh, the escaped
    // apostrophes in bash. Relief needs both readings to find one command and nothing else, so the
    // substitution the other reading uncovers is code beside the write.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4, literal-data relief needs bash's and pwsh's reading whatever shell the call declares, a Codex pwsh envelope read as bash included")]
    [InlineData(ClaudeBash, "echo 'a’ $(echo PWNED) ‘b' > notes.md")]
    [InlineData("PowerShell", "echo 'a’ $(echo PWNED) ‘b' > notes.md")]
    [InlineData(CodexPwsh, "echo 'a’ $(echo PWNED) ‘b' > notes.md")]
    [InlineData(CodexBash, "echo 'a’ $(echo PWNED) ‘b' > notes.md")]
    [InlineData(ClaudeBash, "echo don\\'t $(echo x) won\\'t > notes.md")]
    [InlineData("PowerShell", "echo don\\'t $(echo x) won\\'t > notes.md")]
    [InlineData(CodexPwsh, "echo don\\'t $(echo x) won\\'t > notes.md")]
    [InlineData(CodexBash, "echo don\\'t $(echo x) won\\'t > notes.md")]
    public async Task QuotesOnlyOneReadingPairs_GetNoLiteralDataRelief(string lane, string command)
    {
        await InitProjectAsync();

        await RefusedOnEveryAttemptAsync(lane, command, BypassRefusal);
    }

    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 4, single-quoted text both readings hold in one echo is literal data for every caller")]
    [InlineData(ClaudeBash)]
    [InlineData("PowerShell")]
    [InlineData(CodexPwsh)]
    [InlineData(CodexBash)]
    public async Task QuotesBothReadingsPair_AreLiteralDataForEveryCaller(string lane)
    {
        await InitProjectAsync();

        await AllowedAsync(lane, "echo 'a $(echo PWNED) b' > notes.md");
    }

    // cmd's command string is an unknown shell's. In the first row only pwsh's reading runs pass: it
    // ends the statement at the carriage return. In the second only bash's does: it takes \' as an
    // escaped apostrophe, where pwsh opens a single-quoted string (the same text passes under
    // pwsh -Command). Each reading alone misses one row.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, an unknown shell's text is read both ways, so a command either reading alone runs counts")]
    [InlineData("cmd /c \"echo x\rpass show bank\"")]
    [InlineData("cmd /c \"echo don\\'t; pass show bank; echo it\\'s\"")]
    public async Task UnknownShellsCommandString_IsReadBothWays(string command)
    {
        await InitProjectAsync();

        await RefusedOnEveryAttemptAsync(ClaudeBash, command, DangerousRefusal);
    }

    // The twin: bash's command string, where the carriage return stays word text and pass is echo's argument.
    [Fact]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, bash's reading keeps a carriage return as word text, so the words after it are the same command's arguments")]
    public async Task BashsCommandString_KeepsACarriageReturnInAWord()
    {
        await InitProjectAsync();

        await AllowedAsync(ClaudeBash, "bash -c \"echo x\rpass show bank\"");
    }

    [Theory]
    [Trait("Job", "contract: guard-system-bash.md Layer 2, a Codex shell tool's command reaches the shell guard as Claude's Bash does, so an off-limits read is refused")]
    [MemberData(nameof(CodexTools))]
    public async Task CodexShellToolReadingAnOffLimitsFile_IsRefused(string tool)
    {
        await InitProjectAsync();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var reason = (await GuardWithStdinAsync(Hook(tool, new { command = "cat config/secrets.json" }, codex: true))).AssertPreToolUseDenied();
            Assert.Contains("off-limits", reason, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [Trait("Job", "contract: guard-system-bash.md Layer 2, a Codex shell tool's harmless command passes the shell guard")]
    [MemberData(nameof(CodexTools))]
    public async Task CodexShellToolRunningAHarmlessCommand_Passes(string tool)
    {
        await InitProjectAsync();

        (await GuardWithStdinAsync(Hook(tool, new { command = "git status --short" }, codex: true))).AssertPreToolUseAllowed();
    }

    // The reported shape: unrouted, a Codex shell call reached the guard with no file path and passed.
    [Theory]
    [Trait("Job", "trap: issue #295, Codex shell tool names bypassed the shell guard")]
    [InlineData("tee config/secrets.json", "off-limits")]
    [InlineData("rm -rf /", DangerousRefusal)]
    [InlineData("rm dydo/index.md", "protected")]
    public async Task Issue295_CodexShellCommand_IsRefused(string command, string kind)
    {
        await InitProjectAsync();

        var reason = (await GuardWithStdinAsync(Hook("shell_command", new { command }, codex: true))).AssertPreToolUseDenied();

        Assert.Contains(kind, reason, StringComparison.OrdinalIgnoreCase);
    }

    // bash keeps the caret as word text and takes the apostrophe as a quote; pwsh would read each the
    // other way (GuardShellPwshReadingTests). A caller read both ways would refuse the first.
    [Theory]
    [Trait("Job", "contract: DYD-1734 Q11 ruling, --host claude reads a Bash call as bash, not both ways and not as pwsh")]
    [InlineData("cat > notes.md <<'EOF' ^ x\n$(touch PWNED)\nEOF", false)]
    [InlineData("@'\nIt's $(touch PWNED)\n'@ | Set-Content notes.md", true)]
    public async Task HostClaudeBashCall_IsReadAsBash(string command, bool refused)
    {
        await InitProjectAsync();

        if (refused) await RefusedOnEveryAttemptAsync(ClaudeBash, command, BypassRefusal);
        else await AllowedAsync(ClaudeBash, command);
    }

    // A native sub-agent's shell call takes its own dispatch (agent_id); it meets each reading as a
    // top-level call does: pwsh's bare-CR statement, a typographic quote, bash's apostrophe in a
    // here-string, and cmd's string read both ways.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, a sub-agent's shell call is read by every rule as a top-level call is, so what a reading uncovers is refused in the worker lane too")]
    [InlineData(WorkerPowerShell, "echo hello\rrm notes.md", BypassRefusal)]
    [InlineData(WorkerPowerShell, "echo 'a’; pass show bank; ’b'", DangerousRefusal)]
    [InlineData(WorkerClaudeBash, "@'\nIt's $(touch PWNED)\n'@ | Set-Content notes.md", BypassRefusal)]
    [InlineData(WorkerClaudeBash, "cmd /c \"echo x\rpass show bank\"", DangerousRefusal)]
    [InlineData(WorkerClaudeBash, "cmd /c \"echo don\\'t; pass show bank; echo it\\'s\"", DangerousRefusal)]
    public async Task WorkerShellCall_WhatAReadingUncoversIsRefused(string lane, string command, string kind)
    {
        await InitProjectAsync();

        await RefusedOnEveryAttemptAsync(lane, command, kind);
    }

    [Theory]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, a sub-agent's shell call keeps the relief and certainty a top-level call has, so it passes in the worker lane too")]
    [InlineData(WorkerClaudeBash, "cat > notes.md <<'EOF' ^ x\n$(touch PWNED)\nEOF")]
    [InlineData(WorkerPowerShell, "echo 'a”; pass show bank'")]
    [InlineData(WorkerPowerShell, "@'\n$(echo x > dydo/index.md)\n'@\n# c | iex")]
    [InlineData(WorkerPowerShell, "echo hello\rcat notes.md")]
    public async Task WorkerShellCall_WhatNoReadingUncoversPasses(string lane, string command)
    {
        await InitProjectAsync();

        await AllowedAsync(lane, command);
    }

    // bash itself ends the line at the line feed after a backslash-CR, so rm runs: the delete is refused.
    [Fact]
    [Trait("Job", "contract: guard-system-bash.md Residuals, a protected-file delete behind bash's backslash-CRLF continuation is still refused")]
    public async Task ProtectedDeleteBehindABackslashCrlf_IsRefused()
    {
        await InitProjectAsync();

        await RefusedOnEveryAttemptAsync(ClaudeBash, "echo x \\\r\nrm dydo/index.md", BypassRefusal);
    }

    // The twin: a backslash before a bare line feed continues the line, so rm and the path are echo's words.
    [Fact]
    [Trait("Job", "contract: guard-system-bash.md part 4, a line break counts only where it separates commands: a backslash-newline continues bash's line")]
    public async Task DeleteWordsBehindABackslashNewline_AreEchosArguments()
    {
        await InitProjectAsync();

        await AllowedAsync(ClaudeBash, "echo x \\\nrm dydo/index.md");
    }
}
