namespace DynaDocs.Tests.Integration.GuardShell;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardShellDialectTests : ShellReadingCaseBase
{
    private static readonly string[] CodexShellTools = ["shell_command", "exec", "local_shell", "unified_exec", "Bash"];

    public static TheoryData<string> CodexTools() => [.. CodexShellTools];

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4, literal-data relief needs bash's and pwsh's reading whatever shell the call declares, a Codex pwsh envelope read as bash included")]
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
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4, single-quoted text both readings hold in one echo is literal data for every caller")]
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

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, an unknown shell's text is read both ways, so a command either reading alone runs counts")]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, an unknown shell's text is read both ways, so a command either reading alone runs counts")]
    [InlineData("cmd /c \"echo x\rpass show bank\"")]
    [InlineData("cmd /c \"echo don\\'t; pass show bank; echo it\\'s\"")]
    public async Task UnknownShellsCommandString_IsReadBothWays(string command)
    {
        await InitProjectAsync();

        await RefusedOnEveryAttemptAsync(ClaudeBash, command, DangerousRefusal);
    }

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, bash's reading keeps a carriage return as word text, so the words after it are the same command's arguments")]
    [Trait("Job", "contract: guard-system-bash.md PowerShell's reading, bash's reading keeps a carriage return as word text, so the words after it are the same command's arguments")]
    public async Task BashsCommandString_KeepsACarriageReturnInAWord()
    {
        await InitProjectAsync();

        await AllowedAsync(ClaudeBash, "bash -c \"echo x\rpass show bank\"");
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md Layer 2, a Codex shell tool's command reaches the shell guard as Claude's Bash does, so an off-limits read is refused")]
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
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md Layer 2, a Codex shell tool's harmless command passes the shell guard")]
    [Trait("Job", "contract: guard-system-bash.md Layer 2, a Codex shell tool's harmless command passes the shell guard")]
    [MemberData(nameof(CodexTools))]
    public async Task CodexShellToolRunningAHarmlessCommand_Passes(string tool)
    {
        await InitProjectAsync();

        (await GuardWithStdinAsync(Hook(tool, new { command = "git status --short" }, codex: true))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("Codex shell tool names bypassed the shell guard")]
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

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("host claude reads a Bash call as bash, not both ways and not as pwsh")]
    [Trait("Job", "contract: DYD-1734 Q11 ruling, --host claude reads a Bash call as bash, not both ways and not as pwsh")]
    [InlineData("cat > notes.md <<'EOF' ^ x\n$(touch PWNED)\nEOF", false)]
    [InlineData("@'\nIt's $(touch PWNED)\n'@ | Set-Content notes.md", true)]
    public async Task HostClaudeBashCall_IsReadAsBash(string command, bool refused)
    {
        await InitProjectAsync();

        if (refused) await RefusedOnEveryAttemptAsync(ClaudeBash, command, BypassRefusal);
        else await AllowedAsync(ClaudeBash, command);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, a sub-agent's shell call is read by every rule as a top-level call is, so what a reading uncovers is refused in the worker lane too")]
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
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md PowerShell's reading, a sub-agent's shell call keeps the relief and certainty a top-level call has, so it passes in the worker lane too")]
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

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md Residuals, a protected-file delete behind bash's backslash-CRLF continuation is still refused")]
    [Trait("Job", "contract: guard-system-bash.md Residuals, a protected-file delete behind bash's backslash-CRLF continuation is still refused")]
    public async Task ProtectedDeleteBehindABackslashCrlf_IsRefused()
    {
        await InitProjectAsync();

        await RefusedOnEveryAttemptAsync(ClaudeBash, "echo x \\\r\nrm dydo/index.md", BypassRefusal);
    }

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 4, a line break counts only where it separates commands: a backslash-newline continues bash's line")]
    [Trait("Job", "contract: guard-system-bash.md part 4, a line break counts only where it separates commands: a backslash-newline continues bash's line")]
    public async Task DeleteWordsBehindABackslashNewline_AreEchosArguments()
    {
        await InitProjectAsync();

        await AllowedAsync(ClaudeBash, "echo x \\\nrm dydo/index.md");
    }
}
