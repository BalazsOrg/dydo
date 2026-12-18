namespace DynaDocs.Tests.Integration.GuardShell;

/// <summary>
/// The protected tier through the shell: every extracted operation that is not a read of a protected
/// path is refused, naming the operation, and reading one passes. dydo's own commands and git pass,
/// and meet the checks for any path they name (dydo/understand/guard-system-paths.md Protected,
/// guard-system-bash.md part 5, files-off-limits.md Protected Patterns).
/// </summary>
[Collection("Integration")]
public sealed class GuardShellProtectedTests : GuardShellFileCaseBase
{
    // The command word each refusal's Detected line names, and the path it names. A move or copy
    // changes both ends: a protected file moved away, copied over or copied out (DYD-1734's cut rows).
    [Theory]
    [Trait("Job", "contract: guard-system-paths.md every shell operation that is not a read of a protected path is refused - write, delete, move, copy, permission change - with Detected naming it; the whitelist does not apply; every caller")]
    [InlineData("Bash", "echo x > dydo/index.md", "dydo/index.md", ">", null)]
    [InlineData("Bash", "printf x >> dydo.json", "dydo.json", ">>", null)]
    [InlineData("Bash", "tee dydo/files-off-limits.md", "dydo/files-off-limits.md", "tee", null)]
    [InlineData("Bash", "touch docs/charter.md", "docs/charter.md", "touch", null)]
    [InlineData("Bash", "truncate -s 0 dydo/index.md", "dydo/index.md", "truncate", null)]
    [InlineData("Bash", "sed --in-place 's/a/b/' docs/charter.md", "docs/charter.md", "sed -i", null)]
    [InlineData("Bash", "rm dydo/files-off-limits.md", "dydo/files-off-limits.md", "rm", null)]
    [InlineData("Bash", "unlink docs/charter.md", "docs/charter.md", "unlink", null)]
    [InlineData("Bash", "mv dydo/index.md gone.md", "dydo/index.md", "mv", null)]
    [InlineData("Bash", "mv other.md dydo/index.md", "dydo/index.md", "mv", null)]
    [InlineData("Bash", "cp evil.json dydo.json", "dydo.json", "cp", null)]
    [InlineData("Bash", "cp permissive.md dydo/files-off-limits.md", "dydo/files-off-limits.md", "cp", null)]
    [InlineData("Bash", "cp dydo/index.md backup.md", "dydo/index.md", "cp", null)]
    [InlineData("Bash", "cp -t dydo notes.md docs/charter.md", "docs/charter.md", "cp", null)]
    [InlineData("Bash", "ln -sf elsewhere.md docs/charter.md", "docs/charter.md", "ln", null)]
    [InlineData("Bash", "chmod 777 dydo.json", "dydo.json", "chmod", null)]
    [InlineData("Bash", "chown nobody dydo/index.md", "dydo/index.md", "chown", null)]
    [InlineData("Bash", "ls; rm dydo.json", "dydo.json", "rm", null)]
    [InlineData("Bash", "cat notes.md && echo x > docs/charter.md", "docs/charter.md", ">", null)]
    [InlineData("PowerShell", "Set-Content dydo/index.md hello", "dydo/index.md", "Set-Content", null)]
    [InlineData("PowerShell", "Add-Content docs/charter.md hello", "docs/charter.md", "Add-Content", null)]
    [InlineData("PowerShell", "Clear-Content dydo.json", "dydo.json", "Clear-Content", null)]
    [InlineData("PowerShell", "Remove-Item dydo/files-off-limits.md", "dydo/files-off-limits.md", "Remove-Item", null)]
    [InlineData("PowerShell", "Move-Item dydo/index.md gone.md", "dydo/index.md", "Move-Item", null)]
    [InlineData("PowerShell", "Copy-Item -Destination dydo.json notes.md", "dydo.json", "Copy-Item", null)]
    [InlineData("PowerShell", "Set-Acl docs/charter.md", "docs/charter.md", "Set-Acl", null)]
    [InlineData("Bash", "rm dydo/index.md", "dydo/index.md", "rm", "wkr-1")]
    [InlineData("Bash", "mv notes.md docs/charter.md", "docs/charter.md", "mv", "wkr-1")]
    [InlineData("PowerShell", "Set-Content dydo.json x", "dydo.json", "Set-Content", "wkr-1")]
    public async Task ProtectedPath_EveryShellChange_IsRefusedNamingTheOperation(
        string tool, string command, string path, string commandWord, string? agentId)
    {
        await InitWithTiersAsync();

        var reason = await AssertRefusedTwiceAsync(tool, command, agentId);

        Assert.StartsWith(ProtectedRefusal, reason);
        Assert.Contains($"Path: {path}", reason);
        Assert.Matches($@"Detected: \w+ via {System.Text.RegularExpressions.Regex.Escape(commandWord)}(\r?\n|$)", reason);
    }

    // The one Detected line the spec prints in full (guard-system-paths.md).
    [Fact]
    [Trait("Job", "contract: guard-system-paths.md a sed -i on a protected path is refused as Detected: Write via sed -i")]
    public async Task ProtectedPath_SedInPlace_IsDetectedAsAWriteViaSedI()
    {
        await InitWithTiersAsync();

        var reason = await AssertRefusedTwiceAsync("Bash", "sed -i 's/a/b/' dydo/index.md");

        Assert.StartsWith(ProtectedRefusal, reason);
        Assert.Contains("Path: dydo/index.md", reason);
        Assert.Contains("Detected: Write via sed -i", reason);
    }

    // Claude Code hands absolute paths; the protected tier matches one inside the project as repo-relative.
    [Fact]
    [Trait("Job", "contract: guard-system-paths.md a shell change to a protected file named by its absolute path inside the project is refused, and reading it that way passes")]
    public async Task ProtectedPath_ByItsAbsolutePath_IsRefusedForAChangeOnly()
    {
        await InitWithTiersAsync();
        var path = BashWord($"{TestDir}/dydo/index.md");

        Assert.StartsWith(ProtectedRefusal, await AssertRefusedTwiceAsync("Bash", $"rm {path}"));
        (await ShellCallAsync("Bash", $"cat {path}")).AssertPreToolUseAllowed();
    }

    [Theory]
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

    // dydo's own commands rewrite what they manage and name no path, so they pass; a path one does
    // name, through a redirection, meets the tiers like any other command's.
    [Theory]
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

    // Git is no file operation the shell rules extract: it changes no file these commands name, so a
    // protected path it reads or stages is no write (DYD-1734's cut rows, carried in).
    [Theory]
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
