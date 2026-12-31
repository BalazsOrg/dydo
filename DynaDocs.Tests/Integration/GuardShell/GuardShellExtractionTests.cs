namespace DynaDocs.Tests.Integration.GuardShell;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardShellExtractionTests : GuardShellFileCaseBase
{
    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 3 a cd chained with another command is refused with coaching to run it separately, for every caller; skipped for dydo's own commands")]
    [Trait("Job", "contract: guard-system-bash.md part 3 a cd chained with another command is refused with coaching to run it separately, for every caller; skipped for dydo's own commands")]
    [InlineData("Bash", "cd /tmp && ls", null, true)]
    [InlineData("Bash", "cd src; ls", null, true)]
    [InlineData("Bash", "cd \"my dir\" && make", null, true)]
    [InlineData("Bash", "cd 'my dir'; make", null, true)]
    [InlineData("Bash", "pushd src && make", null, true)]
    [InlineData("PowerShell", "Set-Location src; Get-ChildItem", null, true)]
    [InlineData("PowerShell", "sl src; Get-ChildItem", null, true)]
    [InlineData("PowerShell", "Push-Location src; Get-ChildItem", null, true)]
    [InlineData("Bash", "cd src && ls", "wkr-1", true)]
    [InlineData("Bash", "cd src", null, false)]
    [InlineData("PowerShell", "Set-Location src", null, false)]
    [InlineData("Bash", "cd src && dydo check", null, false)]
    [InlineData("PowerShell", "Set-Location src; dydo whoami", null, false)]
    public async Task ChainedCd_IsRefusedWithCoaching_ExceptForDydo(string tool, string command, string? agentId, bool refused)
    {
        await InitWithTiersAsync();

        var result = await ShellCallAsync(tool, command, agentId);

        if (!refused) { result.AssertPreToolUseAllowed(); return; }
        var reason = result.AssertPreToolUseDenied();
        Assert.Contains("cd", reason);
        Assert.Contains("separately", reason);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("an fd-numbered, clobbering or >& redirection writes its target like plain > (guard-system-bash.md part 5), also inside a substitution, a group or after a continuation")]
    [Trait("Job", "trap: DYD-640 an fd-numbered, clobbering or >& redirection writes its target like plain > (guard-system-bash.md part 5), also inside a substitution, a group or after a continuation")]
    [InlineData("printf x 1> dydo/index.md", "protected")]
    [InlineData("printf x 2> dydo/index.md", "protected")]
    [InlineData("printf x 3> dydo/index.md", "protected")]
    [InlineData("printf x 1>> dydo/index.md", "protected")]
    [InlineData("printf x 1>| dydo/index.md", "protected")]
    [InlineData("printf x >| dydo/index.md", "protected")]
    [InlineData("printf x &> dydo/index.md", "protected")]
    [InlineData("printf x &>> dydo/index.md", "protected")]
    [InlineData("printf x >&dydo/index.md", "protected")]
    [InlineData("printf word2>dydo/index.md", "protected")]
    [InlineData("printf x 1> .env.local", "off-limits")]
    [InlineData("printf x 2>> .env.local", "off-limits")]
    [InlineData("x=$(printf y 2>dydo/index.md)", "deny")]
    [InlineData("x=`printf y 2>>dydo/index.md`", "deny")]
    [InlineData("{ printf y >&dydo/index.md; }", "deny")]
    [InlineData("printf y 2>\\\ndydo/index.md", "deny")]
    public async Task DescriptorRedirection_ToAGuardedPath_IsRefused(string command, string expected)
    {
        await InitWithTiersAsync();

        foreach (var tool in new[] { "Bash", "PowerShell" })
        {
            var reason = await AssertRefusedTwiceAsync(tool, command);
            if (expected == "protected") Assert.StartsWith(ProtectedRefusal, reason);
            if (expected == "off-limits") AssertOffLimits(reason, ".env*");
        }
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("fd duplication or close and a sink (/dev/null, /dev/std*, /dev/tty, /dev/fd/N, PowerShell's unquoted $null) write no file; any other word the shell writes beside a $ word is refused")]
    [Trait("Job", "trap: DYD-640 fd duplication or close and a sink (/dev/null, /dev/std*, /dev/tty, /dev/fd/N, PowerShell's unquoted $null) write no file; any other word the shell writes beside a $ word is refused")]
    [InlineData("Bash", "command -v \"$TOOL\" >/dev/null || echo missing", false)]
    [InlineData("Bash", "command -v \"$TOOL\" >result.log || echo missing", true)]
    [InlineData("Bash", "echo $HOME 2>/dev/null", false)]
    [InlineData("Bash", "echo $HOME 1>/dev/null", false)]
    [InlineData("Bash", "echo $HOME 1>/dev/stdout", false)]
    [InlineData("Bash", "echo $HOME 2>/dev/stderr", false)]
    [InlineData("Bash", "echo $HOME 2>/dev/tty", false)]
    [InlineData("Bash", "echo $HOME 3>/dev/fd/1", false)]
    [InlineData("Bash", "echo $HOME 2>&1", false)]
    [InlineData("Bash", "echo $HOME >&2", false)]
    [InlineData("Bash", "echo $HOME 2>&-", false)]
    [InlineData("Bash", "echo $HOME 3>&1-", false)]
    [InlineData("Bash", "out=$(git status 2>&1)", false)]
    [InlineData("Bash", "x=$(git status 2>/dev/null)suffix", false)]
    [InlineData("Bash", "x=`git status 2>/dev/null`suffix", false)]
    [InlineData("Bash", "echo \"$HOME\" 2>\\\n/dev/null", false)]
    [InlineData("PowerShell", "Get-ChildItem $HOME 2>$null", false)]
    [InlineData("PowerShell", "Invoke-Command { Get-ChildItem $HOME 2>$null}", false)]
    [InlineData("Bash", "echo $HOME 2>$null", true)]
    [InlineData("PowerShell", "Get-ChildItem $HOME 2>>'$null'", true)]
    [InlineData("PowerShell", "Get-ChildItem $HOME 2>\"$null\"", true)]
    [InlineData("Bash", "echo $HOME 2>/dev/null}", true)]
    [InlineData("Bash", "echo $HOME >&\"1)\"", true)]
    [InlineData("Bash", "fd=notes.md; printf x >&$fd", true)]
    [InlineData("Bash", "echo $HOME > notes.md", true)]
    public async Task SinkOrDuplication_BesideADollarWord_WritesNoFile(string tool, string command, bool refused)
    {
        await InitWithTiersAsync();

        var result = await ShellCallAsync(tool, command);

        Assert.Equal(refused ? "deny" : "allow", Decision(result));
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 5 a command whose name is a variable is unknown and its path arguments are uncertain writes (issue #86), so it is refused; with no path argument it passes")]
    [Trait("Job", "contract: guard-system-bash.md part 5 a command whose name is a variable is unknown and its path arguments are uncertain writes (issue #86), so it is refused; with no path argument it passes")]
    [InlineData("Bash", "$CMD dydo/files-off-limits.md", true)]
    [InlineData("Bash", "$CMD notes.md", true)]
    [InlineData("Bash", "`get_cmd` notes.txt", true)]
    [InlineData("Bash", "$(echo tee) notes.txt", true)]
    [InlineData("PowerShell", "$CMD notes.md", true)]
    [InlineData("Bash", "$CMD --version", false)]
    [InlineData("PowerShell", "$CMD", false)]
    public async Task VariableCommandName_WithAPathArgument_IsRefused(string tool, string command, bool refused)
    {
        await InitWithTiersAsync();

        Assert.Equal(refused ? "deny" : "allow", Decision(await ShellCallAsync(tool, command)));
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 5 a PowerShell assignment from a content reader (Get-Content, gc, cat, type, Select-String; spaced or not) is a read of its path, any other assignment stays an unknown command")]
    [Trait("Job", "contract: guard-system-bash.md part 5 a PowerShell assignment from a content reader (Get-Content, gc, cat, type, Select-String; spaced or not) is a read of its path, any other assignment stays an unknown command; trap: DYD-406 GS-01")]
    [InlineData(GuardRetroCommands.Gs01SlicedRead, "allow")]
    [InlineData(GuardRetroCommands.Gs01SelectStringRead, "allow")]
    [InlineData("$p = Get-Content dydo/index.md; $p[0..5]", "allow")]
    [InlineData("$p=Get-Content notes.md", "allow")]
    [InlineData("$p = gc notes.md", "allow")]
    [InlineData("$p = cat notes.md", "allow")]
    [InlineData("$p = type notes.md", "allow")]
    [InlineData("$p = Select-String x notes.md", "allow")]
    [InlineData("$p = Get-Content .env.local", "off-limits")]
    [InlineData("$x = Remove-Item notes.md", "deny")]
    [InlineData("$x = Set-Content notes.md hi", "deny")]
    [InlineData("$p = Get-Content notes.md; Set-Content notes.md $p", "deny")]
    [InlineData("$p=Get-Content notes.md | Set-Content dydo/index.md", "deny")]
    public async Task PowerShellAssignment_FromAContentReader_IsARead(string command, string expected)
    {
        await InitWithTiersAsync();

        var result = await ShellCallAsync("PowerShell", command);

        if (expected == "allow") result.AssertPreToolUseAllowed();
        else if (expected == "off-limits") AssertOffLimits(result.AssertPreToolUseDenied(), ".env*");
        else result.AssertPreToolUseDenied();
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the command string bash -c, sh -c or zsh -c runs is analysed for its file operations, a flag cluster holding c included (guard-system-bash.md part 5); an ordinary one passes")]
    [Trait("Job", "trap: issue #85 the command string bash -c, sh -c or zsh -c runs is analysed for its file operations, a flag cluster holding c included (guard-system-bash.md part 5); an ordinary one passes")]
    [InlineData("bash -c \"tee config/secrets.json\"", "off-limits **/secrets.json")]
    [InlineData("zsh -c 'cat .env.local'", "off-limits .env*")]
    [InlineData("sh -c 'rm dydo/index.md'", "protected")]
    [InlineData("bash -xc \"echo x > dydo.json\"", "protected")]
    [InlineData("bash -c \"cat notes.md; mv docs/charter.md old.md\"", "protected")]
    [InlineData("bash -c \"cat notes.md\"", "allow")]
    [InlineData("sh -c 'echo hi > notes.md'", "allow")]
    public async Task ShellCommandString_IsAnalysedForItsFileOperations(string command, string expected)
    {
        await InitWithTiersAsync();

        var result = await ShellCallAsync("Bash", command);

        if (expected == "allow") result.AssertPreToolUseAllowed();
        else if (expected == "protected") Assert.StartsWith(ProtectedRefusal, result.AssertPreToolUseDenied());
        else AssertOffLimits(result.AssertPreToolUseDenied(), expected["off-limits ".Length..]);
    }
}
