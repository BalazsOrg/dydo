namespace DynaDocs.Tests.Integration.GuardShell;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardShellProtectedTests : GuardShellFileCaseBase
{
    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md every shell operation that is not a read of a protected path is refused - write, delete, move, copy, permission change - with Detected naming that kind and its command; the whitelist does not apply; every caller")]
    [Trait("Job", "contract: guard-system-paths.md every shell operation that is not a read of a protected path is refused - write, delete, move, copy, permission change - with Detected naming that kind and its command; the whitelist does not apply; every caller")]
    [InlineData("Bash", "echo x > dydo/index.md", "dydo/index.md", "write", ">", null)]
    [InlineData("Bash", "printf x >> dydo.json", "dydo.json", "write", ">>", null)]
    [InlineData("Bash", "tee dydo/files-off-limits.md", "dydo/files-off-limits.md", "write", "tee", null)]
    [InlineData("Bash", "touch docs/charter.md", "docs/charter.md", "write", "touch", null)]
    [InlineData("Bash", "truncate -s 0 dydo/index.md", "dydo/index.md", "write", "truncate", null)]
    [InlineData("Bash", "sed --in-place 's/a/b/' docs/charter.md", "docs/charter.md", "write", "sed -i", null)]
    [InlineData("Bash", "rm dydo/files-off-limits.md", "dydo/files-off-limits.md", "delete", "rm", null)]
    [InlineData("Bash", "unlink docs/charter.md", "docs/charter.md", "delete", "unlink", null)]
    [InlineData("Bash", "mv dydo/index.md gone.md", "dydo/index.md", "move", "mv", null)]
    [InlineData("Bash", "mv other.md dydo/index.md", "dydo/index.md", "move", "mv", null)]
    [InlineData("Bash", "cp evil.json dydo.json", "dydo.json", "copy", "cp", null)]
    [InlineData("Bash", "cp permissive.md dydo/files-off-limits.md", "dydo/files-off-limits.md", "copy", "cp", null)]
    [InlineData("Bash", "cp dydo/index.md backup.md", "dydo/index.md", "copy", "cp", null)]
    [InlineData("Bash", "cp -t dydo notes.md docs/charter.md", "docs/charter.md", "copy", "cp", null)]
    [InlineData("Bash", "ln -sf elsewhere.md docs/charter.md", "docs/charter.md", "write", "ln", null)]
    [InlineData("Bash", "chmod 777 dydo.json", "dydo.json", "permission change", "chmod", null)]
    [InlineData("Bash", "chown nobody dydo/index.md", "dydo/index.md", "permission change", "chown", null)]
    [InlineData("Bash", "ls; rm dydo.json", "dydo.json", "delete", "rm", null)]
    [InlineData("Bash", "cat notes.md && echo x > docs/charter.md", "docs/charter.md", "write", ">", null)]
    [InlineData("PowerShell", "Set-Content dydo/index.md hello", "dydo/index.md", "write", "Set-Content", null)]
    [InlineData("PowerShell", "Add-Content docs/charter.md hello", "docs/charter.md", "write", "Add-Content", null)]
    [InlineData("PowerShell", "Clear-Content dydo.json", "dydo.json", "write", "Clear-Content", null)]
    [InlineData("PowerShell", "Remove-Item dydo/files-off-limits.md", "dydo/files-off-limits.md", "delete", "Remove-Item", null)]
    [InlineData("PowerShell", "Move-Item dydo/index.md gone.md", "dydo/index.md", "move", "Move-Item", null)]
    [InlineData("PowerShell", "Copy-Item -Destination dydo.json notes.md", "dydo.json", "copy", "Copy-Item", null)]
    [InlineData("PowerShell", "Set-Acl docs/charter.md", "docs/charter.md", "permission change", "Set-Acl", null)]
    [InlineData("Bash", "rm dydo/index.md", "dydo/index.md", "delete", "rm", "wkr-1")]
    [InlineData("Bash", "mv notes.md docs/charter.md", "docs/charter.md", "move", "mv", "wkr-1")]
    [InlineData("Bash", "chmod 600 dydo.json", "dydo.json", "permission change", "chmod", "wkr-1")]
    [InlineData("PowerShell", "Set-Content dydo.json x", "dydo.json", "write", "Set-Content", "wkr-1")]
    [InlineData("PowerShell", "Copy-Item notes.md docs/charter.md", "docs/charter.md", "copy", "Copy-Item", "wkr-1")]
    public async Task ProtectedPath_EveryShellChange_IsRefusedNamingTheOperation(
        string tool, string command, string path, string kind, string commandWord, string? agentId)
    {
        await InitWithTiersAsync();

        var reason = await AssertRefusedTwiceAsync(tool, command, agentId);

        Assert.StartsWith(ProtectedRefusal, reason);
        Assert.Contains($"Path: {path}", reason);
        var detected = System.Text.RegularExpressions.Regex.Match(reason, @"Detected: (?<kind>[^\r\n]+?) via (?<command>[^\r\n]+)");
        Assert.True(detected.Success, $"No Detected line in: {reason}");
        Assert.Equal(kind.Replace(" ", ""), detected.Groups["kind"].Value.Replace(" ", ""), ignoreCase: true);
        Assert.Equal(commandWord, detected.Groups["command"].Value.TrimEnd());
    }

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md a sed -i on a protected path is refused as Detected: Write via sed -i")]
    [Trait("Job", "contract: guard-system-paths.md a sed -i on a protected path is refused as Detected: Write via sed -i")]
    public async Task ProtectedPath_SedInPlace_IsDetectedAsAWriteViaSedI()
    {
        await InitWithTiersAsync();

        var reason = await AssertRefusedTwiceAsync("Bash", "sed -i 's/a/b/' dydo/index.md");

        Assert.StartsWith(ProtectedRefusal, reason);
        Assert.Contains("Path: dydo/index.md", reason);
        Assert.Contains("Detected: Write via sed -i", reason);
    }

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md a shell change to a protected file named by its absolute path inside the project is refused, and reading it that way passes")]
    [Trait("Job", "contract: guard-system-paths.md a shell change to a protected file named by its absolute path inside the project is refused, and reading it that way passes")]
    public async Task ProtectedPath_ByItsAbsolutePath_IsRefusedForAChangeOnly()
    {
        await InitWithTiersAsync();
        var path = BashWord($"{TestDir}/dydo/index.md");

        Assert.StartsWith(ProtectedRefusal, await AssertRefusedTwiceAsync("Bash", $"rm {path}"));
        (await ShellCallAsync("Bash", $"cat {path}")).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md the protected tier binds on the mutating call only: a shell read of a protected path passes (cat, head, search, a sed with no -i), for every caller")]
    [Trait("Job", "contract: guard-system-paths.md the protected tier binds on the mutating call only: a shell read of a protected path passes (cat, head, search, a sed with no -i), for every caller")]
    [InlineData("Bash", "cat dydo/index.md", null)]
    [InlineData("Bash", "head -n 5 dydo.json", null)]
    [InlineData("Bash", "tail dydo/files-off-limits.md", null)]
    [InlineData("Bash", "grep -n Protected dydo/files-off-limits.md", null)]
    [InlineData("Bash", "rg charter docs/charter.md", null)]
    [InlineData("Bash", "wc -l < docs/charter.md", null)]
    [InlineData("Bash", "sed -n 1,5p dydo/index.md", null)]
    [InlineData("Bash", "awk 'NR<3' dydo.json", null)]
    [InlineData("Bash", "cat dydo/index.md | tee notes.md", null)]
    [InlineData("PowerShell", "Get-Content dydo/index.md", null)]
    [InlineData("PowerShell", "gc dydo.json | Select-String nudges", null)]
    [InlineData("PowerShell", "Select-String Protected dydo/files-off-limits.md", null)]
    [InlineData("Bash", "cat dydo/index.md", "wkr-1")]
    [InlineData("PowerShell", "Get-Content docs/charter.md", "wkr-1")]
    public async Task ProtectedPath_ShellRead_Passes(string tool, string command, string? agentId)
    {
        await InitWithTiersAsync();

        (await ShellCallAsync(tool, command, agentId)).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md a dydo command line has no file path to extract and passes, while the path checks apply to dydo's own commands for any path they name")]
    [Trait("Job", "contract: guard-system-paths.md a dydo command line has no file path to extract and passes, while the path checks apply to dydo's own commands for any path they name")]
    [InlineData("dydo index", "allow")]
    [InlineData("dydo fix", "allow")]
    [InlineData("dydo index > notes.md", "allow")]
    [InlineData("dydo index > dydo/index.md", "protected")]
    [InlineData("dydo fix 2>> dydo.json", "protected")]
    [InlineData("dydo check 2> .env.local", "off-limits")]
    public async Task DydoCommand_Passes_ButMeetsTheTiersForAPathItNames(string command, string expected)
    {
        await InitWithTiersAsync();

        var result = await ShellCallAsync("Bash", command);

        if (expected == "allow") result.AssertPreToolUseAllowed();
        else if (expected == "protected") Assert.StartsWith(ProtectedRefusal, result.AssertPreToolUseDenied());
        else AssertOffLimits(result.AssertPreToolUseDenied(), ".env*");
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 5 extracts file operations from the commands that read, write, delete, copy, move or change permissions; the git commands the shell rules pass are allowed, a protected path they read included")]
    [Trait("Job", "contract: guard-system-bash.md part 5 extracts file operations from the commands that read, write, delete, copy, move or change permissions; the git commands the shell rules pass are allowed, a protected path they read included")]
    [InlineData("Bash", "git stash")]
    [InlineData("Bash", "git stash pop")]
    [InlineData("Bash", "git stash apply")]
    [InlineData("Bash", "git merge feature-branch")]
    [InlineData("Bash", "git merge --no-ff main")]
    [InlineData("Bash", "git status")]
    [InlineData("Bash", "git commit -m 'test'")]
    [InlineData("Bash", "git diff")]
    [InlineData("Bash", "git log")]
    [InlineData("Bash", "git diff dydo/index.md")]
    [InlineData("Bash", "git log -p -- dydo.json")]
    [InlineData("Bash", "git add dydo/files-off-limits.md")]
    [InlineData("PowerShell", "git stash")]
    [InlineData("PowerShell", "git show HEAD:dydo/index.md")]
    public async Task GitCommandTheShellRulesPass_IsAllowed(string tool, string command)
    {
        await InitWithTiersAsync();

        (await ShellCallAsync(tool, command)).AssertPreToolUseAllowed();
    }
}
