namespace DynaDocs.Tests.Integration.GuardShell;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardShellNudgeReadingTests : ShellNudgeCaseBase
{
    private async Task<string> MeetZap(string tool, string command)
    {
        await InitProjectAsync();
        AddNudges((ZapPattern, ZapWarning, "warn", null));
        return await Meet(Shell(tool, command), ZapWarning);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md every unquoted match counts, arguments of rg, echo and unfamiliar wrappers included; unknown quoted operands count; a line that cannot be read for certain matches as its text does")]
    [Trait("Job", "contract: guard-system-nudges.md every unquoted match counts, arguments of rg, echo and unfamiliar wrappers included; unknown quoted operands count; a line that cannot be read for certain matches as its text does")]
    [InlineData("echo zap-it")]
    [InlineData("rg zap-it docs")]
    [InlineData("some-wrapper --fast zap-it")]
    [InlineData("script -q -c 'zap-it' /dev/null")]
    [InlineData("su -c 'zap-it'")]
    [InlineData("tmux new -d 'zap-it'")]
    [InlineData("unknown-wrapper 'zap-it'")]
    [InlineData("echo \"unclosed; zap-it")]
    public async Task MatchThatCounts_Warns(string command) =>
        Assert.Equal("warned", await MeetZap("Bash", command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md quoted-data relief holds for the four recorded forms: rg -n '…' with its --glob values and paths, git grep -n [-i] -E '…', grep -iE \"…\", and the quoted -match operand of the recorded Get-CimInstance Win32_Process | Where-Object predicates")]
    [Trait("Job", "contract: guard-system-nudges.md quoted-data relief holds for the four recorded forms: rg -n '…' with its --glob values and paths, git grep -n [-i] -E '…', grep -iE \"…\", and the quoted -match operand of the recorded Get-CimInstance Win32_Process | Where-Object predicates")]
    [InlineData("Bash", "rg -n 'zap-it' docs")]
    [InlineData("Bash", "rg -n 'zap-it' --glob '!archive/**' docs src")]
    [InlineData("Bash", "git grep -n -E 'zap-it'")]
    [InlineData("Bash", "git grep -n -i -E 'zap-it' -- docs")]
    [InlineData("Bash", "grep -iE \"zap-it\" notes.md")]
    [InlineData("PowerShell", "Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -match 'zap-it' }")]
    [InlineData("PowerShell", "Get-CimInstance Win32_Process | Where-Object { ([string]$_.CommandLine) -match \"zap-it\" }")]
    public async Task RecordedDataOperand_Passes(string tool, string command) =>
        Assert.Equal("passed", await MeetZap(tool, command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md other operands, option forms and quoted text do not inherit the relief; interpolation and concatenation earn no exemption")]
    [Trait("Job", "contract: guard-system-nudges.md other operands, option forms and quoted text do not inherit the relief; interpolation and concatenation earn no exemption")]
    [InlineData("Bash", "grep 'zap-it' notes.md")]
    [InlineData("Bash", "grep -iE 'zap-it' notes.md")]
    [InlineData("Bash", "git grep -E 'zap-it'")]
    [InlineData("Bash", "rg -n \"zap-it\" docs")]
    [InlineData("Bash", "rg -n \"zap-it $SUFFIX\" docs")]
    [InlineData("Bash", "rg -n 'zap-it'\"$SUFFIX\" docs")]
    [InlineData("PowerShell", "Get-Process | Where-Object { $_.CommandLine -match 'zap-it' }")]
    public async Task UnrecordedOperand_Warns(string tool, string command) =>
        Assert.Equal("warned", await MeetZap(tool, command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md comments and literal data bodies keep their relief; a known shell, eval or remote command string is read recursively, so its recorded data operand stays exempt")]
    [Trait("Job", "contract: guard-system-nudges.md comments and literal data bodies keep their relief; a known shell, eval or remote command string is read recursively, so its recorded data operand stays exempt")]
    [InlineData("Bash", "echo ready # zap-it")]
    [InlineData("Bash", "cat > notes.md <<'EOF'\nzap-it\nEOF")]
    [InlineData("PowerShell", "Write-Output @'\nzap-it\n'@")]
    [InlineData("Bash", "bash -c \"rg -n 'zap-it' docs\"")]
    [InlineData("Bash", "eval \"rg -n 'zap-it' docs\"")]
    [InlineData("Bash", "ssh host \"rg -n 'zap-it' docs\"")]
    [InlineData("Bash", "watch -n 1 \"rg -n 'zap-it' docs\"")]
    public async Task CommentBodyOrInnerDataOperand_Passes(string tool, string command) =>
        Assert.Equal("passed", await MeetZap(tool, command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md executable or unknown script bodies count; other code in a recursively read command string counts; quoted executable paths and substitutions keep their warnings")]
    [Trait("Job", "contract: guard-system-nudges.md executable or unknown script bodies count; other code in a recursively read command string counts; quoted executable paths and substitutions keep their warnings")]
    [InlineData("cat <<'EOF' | bash\nzap-it\nEOF")]
    [InlineData("cat <<'EOF' | unknown-wrapper\nzap-it\nEOF")]
    [InlineData("sort <<'EOF'\nzap-it\nEOF")]
    [InlineData("bash -c \"rg -n 'zap-it' docs; zap-it now\"")]
    [InlineData("eval \"rg -n 'zap-it' docs; zap-it now\"")]
    [InlineData("ssh host \"rg -n 'zap-it' docs; zap-it now\"")]
    [InlineData("watch -n 1 \"rg -n 'zap-it' docs; zap-it now\"")]
    [InlineData("\"/usr/local/bin/zap-it\" now")]
    [InlineData("echo $(zap-it now)")]
    [InlineData("echo \"$(zap-it now)\"")]
    public async Task CodeTheShellRuns_Warns(string command) =>
        Assert.Equal("warned", await MeetZap("Bash", command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md closing and reopening a Bash quote cannot acquire relief from a harmless inner body; guard-system-nudges.md every unquoted match counts, and concatenation earns no exemption")]
    [Trait("Job", "contract: guard-system-bash.md closing and reopening a Bash quote cannot acquire relief from a harmless inner body; guard-system-nudges.md every unquoted match counts, and concatenation earns no exemption")]
    [InlineData("bash -c 'rg -n '\"'\"'zap-it'\"'\"' docs'")]
    [InlineData("bash -c rg\\ -n\\ \\'zap-it\\'\\ docs")]
    public async Task CommandStringBuiltFromPieces_Warns(string command) =>
        Assert.Equal("warned", await MeetZap("Bash", command));

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md the message's capture comes from the first match that counts: in rg -n 'text; npm install example' docs; npm install real it belongs to the real launch")]
    [Trait("Job", "contract: guard-system-nudges.md the message's capture comes from the first match that counts: in rg -n 'text; npm install example' docs; npm install real it belongs to the real launch")]
    public async Task Capture_BelongsToTheRealLaunch()
    {
        await InitProjectAsync();
        AddNudges((@"(?:^|[;&|]\s*)npm\s+install\s+(\w+)", "Installing $1 needs a look.", "warn", null));

        var reason = (await GuardWithStdinAsync(Bash("rg -n 'text; npm install example' docs; npm install real"))).AssertPreToolUseDenied();

        Assert.Contains("Installing real needs a look.", reason);
        Assert.DoesNotContain("Installing example", reason);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md the shipped indirect-dydo nudges block dydo run through npx, dotnet, python or a shell (bash, sh, pwsh, powershell), however the line spells the wrapper")]
    [Trait("Job", "contract: guard-system-nudges.md the shipped indirect-dydo nudges block dydo run through npx, dotnet, python or a shell (bash, sh, pwsh, powershell), however the line spells the wrapper")]
    [InlineData("Bash", "npx dydo check")]
    [InlineData("Bash", "npx -q dydo check")]
    [InlineData("Bash", "npx --yes dydo index")]
    [InlineData("Bash", "git status && npx dydo check")]
    [InlineData("Bash", "echo start; npx dydo check")]
    [InlineData("Bash", "dotnet dydo check")]
    [InlineData("Bash", "dotnet tool run dydo check")]
    [InlineData("Bash", "dotnet run -- check")]
    [InlineData("Bash", "python dydo check")]
    [InlineData("Bash", "python3 dydo check")]
    [InlineData("Bash", "py dydo check")]
    [InlineData("Bash", "bash dydo check")]
    [InlineData("Bash", "sh dydo check")]
    [InlineData("Bash", "bash -c \"dydo check\"")]
    [InlineData("Bash", "sh -c 'dydo check'")]
    [InlineData("Bash", "pwsh -Command dydo check")]
    [InlineData("PowerShell", "npx dydo check")]
    [InlineData("PowerShell", "powershell -NoProfile -Command dydo check")]
    public async Task IndirectDydo_IsRefusedOnEveryTry(string tool, string command)
    {
        await InitProjectAsync();

        Assert.Equal("refused", await Meet(Shell(tool, command), ZapWarning));
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-nudges.md the indirect-dydo nudges block a wrapped dydo, not the wrapper running anything else nor dydo from PATH")]
    [Trait("Job", "contract: guard-system-nudges.md the indirect-dydo nudges block a wrapped dydo, not the wrapper running anything else nor dydo from PATH")]
    [InlineData("dydo check")]
    [InlineData("npx prettier --check .")]
    [InlineData("dotnet tool list")]
    [InlineData("dotnet tool run other-tool --flag")]
    [InlineData("bash scripts/build.sh")]
    [InlineData("bash dydo-helper.sh")]
    [InlineData("python tools/dydo_report.py")]
    public async Task WrapperRunningSomethingElse_Passes(string command)
    {
        await InitProjectAsync();

        Assert.Equal("passed", await Meet(Bash(command), ZapWarning));
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a nudge match that times out is refused, not waved through")]
    [Trait("Job", "trap: DYD-610 a nudge match that times out is refused, not waved through")]
    [InlineData("block", "command")]
    [InlineData("warn", "command")]
    [InlineData("notice", "command")]
    [InlineData("warn", "new-file")]
    public async Task NudgeMatchTimeout_IsRefusedOnEveryTry(string severity, string match)
    {
        await InitProjectAsync();
        AddNudges(("^(a+)+$", "Slow nudge.", severity, match == "command" ? null : "new-file"));
        string Call(string text) => match == "command"
            ? Bash(text)
            : Hook("Write", new { file_path = Path.Combine(TestDir, text), content = "x" }, cwd: TestDir);

        Assert.Equal("refused", await Meet(Call(new string('a', 30) + "!"), "Slow nudge."));
        Assert.Equal("passed", await Meet(Call("aaa!"), "Slow nudge."));
    }
}
