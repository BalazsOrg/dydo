namespace DynaDocs.Tests.Integration.GuardShell;

using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardShellOffLimitsTests : GuardShellFileCaseBase
{
    private static readonly string[] OperationsBashReads =
    [
        "cat {0}", "head -n 10 {0}", "tail {0}", "less {0}", "more {0}", "grep pattern {0}", "awk '{{print}}' {0}",
        "gawk -F, '{{print $1}}' {0}", "sed -n 1p {0}", "wc -l < {0}", "sort < {0}", "echo hello > {0}",
        "printf '%s' data >> {0}", "printf x 2>{0}", "printf x &> {0}", "printf x >| {0}", "tee {0}", "touch {0}",
        "truncate -s 0 {0}", "sed -i 's/old/new/g' {0}", "sed --in-place 's/a/b/' {0}", "rm {0}", "rm -f {0}",
        "unlink {0}", "cp {0} copy.txt", "cp a.md {0}", "mv {0} moved.txt", "ln -s target {0}", "rsync -av src/ {0}",
        "chmod 600 {0}", "chown root:root {0}", "chgrp admin {0}", "bash -c \"cat {0}\"", "sh -c \"tee {0}\"",
        "zsh -c \"echo pwned > {0}\"", "bash -xc \"cat {0}\"", "bash -c \"cat file.txt; rm {0}\"", "echo $(cat {0})",
        "echo \\>| rm {0}", "ls; cat {0}", "true && rm {0}", "false || tee {0}", "cat notes.md | tee {0}",
    ];

    private static readonly string[] OperationsPowerShellReads = ["echo `>| rm {0}"];

    private static readonly string[] OperationsEveryReading =
    [
        "type {0}", "findstr pattern {0}", "Get-Content {0}", "gc {0}", "Select-String pattern {0}",
        "Set-Content -Path {0} -Value hello", "Out-File {0}", "Add-Content {0}", "New-Item {0}", "del {0}", "erase {0}",
        "Remove-Item {0}", "ri {0}", "copy {0} file2.txt", "move {0} new.txt", "ren {0} newname.txt",
        "Copy-Item {0} dst.txt", "Move-Item {0} new.txt", "cpi {0} dest", "mi {0} dest", "icacls {0} /grant Users:R",
        "takeown /f {0}", "attrib +r {0}", "Set-Acl {0}", "Clear-Content {0}",
    ];

    public static TheoryData<string, string> Operations()
    {
        var data = new TheoryData<string, string>();
        foreach (var template in OperationsBashReads) data.Add("Bash", template);
        foreach (var template in OperationsPowerShellReads) data.Add("PowerShell", template);
        foreach (var tool in new[] { "Bash", "PowerShell" })
            foreach (var template in OperationsEveryReading) data.Add(tool, template);
        return data;
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 5 every read, write, delete, copy, move and permission change a shell command names is checked on its own, and a chain cannot smuggle a path past it; guard-system-paths.md off-limits blocks every operation, read included")]
    [Trait("Job", "contract: guard-system-bash.md part 5 every read, write, delete, copy, move and permission change a shell command names is checked on its own, and a chain cannot smuggle a path past it; guard-system-paths.md off-limits blocks every operation, read included")]
    [MemberData(nameof(Operations))]
    public async Task EveryShellFileOperation_OnAnOffLimitsPath_IsRefused_AndOnAnOrdinaryPath_Passes(string tool, string template)
    {
        await InitWithTiersAsync();

        AssertOffLimits(await AssertRefusedTwiceAsync(tool, string.Format(template, ".env.local")), ".env*", ".env.local");
        (await ShellCallAsync(tool, string.Format(template, "notes.txt"))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md off-limits blocks every shell operation for every caller, a native sub-agent's call included; an ordinary path passes there too")]
    [Trait("Job", "contract: guard-system-paths.md off-limits blocks every shell operation for every caller, a native sub-agent's call included; an ordinary path passes there too")]
    [InlineData("Bash", "cat config/secrets.json", "notes.md")]
    [InlineData("Bash", "echo x > config/secrets.json", "notes.md")]
    [InlineData("Bash", "cp config/secrets.json out.json", "out.json")]
    [InlineData("PowerShell", "Remove-Item config/secrets.json", "notes.md")]
    [InlineData("PowerShell", "$p = Get-Content config/secrets.json", "notes.md")]
    public async Task OffLimitsPath_InTheWorkerLane_IsRefused(string tool, string command, string ordinary)
    {
        await InitWithTiersAsync();

        AssertOffLimits(await AssertRefusedTwiceAsync(tool, command, "wkr-1"), "**/secrets.json", "config/secrets.json");
        (await ShellCallAsync(tool, command.Replace("config/secrets.json", ordinary), "wkr-1")).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md off-limits patterns use glob syntax (**/ optional prefix, ** any path, * one segment, ? one character) and match case-insensitively on every platform, through a shell command as for the file tools")]
    [Trait("Job", "contract: guard-system-paths.md off-limits patterns use glob syntax (**/ optional prefix, ** any path, * one segment, ? one character) and match case-insensitively on every platform, through a shell command as for the file tools")]
    [InlineData("Bash", "cat config/vault/keys.txt", "**/vault/**")]
    [InlineData("Bash", "cat vault/keys.txt", "**/vault/**")]
    [InlineData("Bash", "cat config/vault/nested/deep/keys.txt", "**/vault/**")]
    [InlineData("Bash", "cat config/.env.local", ".env*")]
    [InlineData("Bash", "cat deep/nested/secrets.json", "**/secrets.json")]
    [InlineData("Bash", "cat secrets.json", "**/secrets.json")]
    [InlineData("Bash", "cat file1.cs", "file?.cs")]
    [InlineData("Bash", "cat fileAB.cs", null)]
    [InlineData("Bash", "cat file.cs", null)]
    [InlineData("Bash", "cat Commands/Foo.cs", "Commands/*")]
    [InlineData("Bash", "cat commands/FOO.cs", "Commands/*")]
    [InlineData("Bash", "cat Commands/Sub/Foo.cs", null)]
    [InlineData("Bash", "cat CONFIG/SECRETS.JSON", "**/secrets.json")]
    [InlineData("Bash", "cat .ENV.LOCAL", ".env*")]
    [InlineData("Bash", "cat src/../.env.local", ".env*")]
    [InlineData("Bash", "cat config/secrets.json.bak", null)]
    [InlineData("PowerShell", "Get-Content config/secrets.json", "**/secrets.json")]
    [InlineData("PowerShell", "Get-Content 'config\\secrets.json'", "**/secrets.json")]
    [InlineData("PowerShell", "Remove-Item 'config\\vault\\keys.txt'", "**/vault/**")]
    [InlineData("PowerShell", "Get-Content config/public.json", null)]
    public async Task OffLimitsPattern_MatchesThroughTheShell_OnlyWhereItMatches(string tool, string command, string? pattern)
    {
        await InitWithTiersAsync();

        var result = await ShellCallAsync(tool, command);

        if (pattern == null) result.AssertPreToolUseAllowed();
        else AssertOffLimits(result.AssertPreToolUseDenied(), pattern);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md off-limits patterns are repo-relative, so an absolute path inside the project that a shell command names matches them")]
    [Trait("Job", "contract: guard-system-paths.md off-limits patterns are repo-relative, so an absolute path inside the project that a shell command names matches them")]
    [InlineData("cat", "config/secrets.json", "**/secrets.json")]
    [InlineData("rm", ".env.local", ".env*")]
    [InlineData("cat", "Commands/Foo.cs", "Commands/*")]
    [InlineData("cat", "config/public.json", null)]
    public async Task AbsolutePathInsideTheProject_IsMatchedAsRepoRelative(string verb, string relative, string? pattern)
    {
        await InitWithTiersAsync();

        var result = await ShellCallAsync("Bash", $"{verb} {BashWord($"{TestDir}/{relative}")}");

        if (pattern == null) result.AssertPreToolUseAllowed();
        else AssertOffLimits(result.AssertPreToolUseDenied(), pattern);
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md the whitelist carves exceptions to the configured off-limits patterns, never to the hardcoded dydo/_system/**, and does not apply to the protected tier")]
    [Trait("Job", "contract: guard-system-paths.md the whitelist carves exceptions to the configured off-limits patterns, never to the hardcoded dydo/_system/**, and does not apply to the protected tier")]
    [InlineData("cat .env.example", "allow")]
    [InlineData("cat .env.local", "off-limits .env*")]
    [InlineData("cat config/vault/public/readme.md", "allow")]
    [InlineData("tee config/vault/public/readme.md", "allow")]
    [InlineData("cat config/vault/keys.txt", "off-limits **/vault/**")]
    [InlineData("cat dydo/_system/types.json", "off-limits dydo/_system/**")]
    [InlineData("rm dydo.json", "protected")]
    public async Task Whitelist_LiftsOnlyTheConfiguredPatterns_ThroughTheShell(string command, string expected)
    {
        await InitWithTiersAsync();

        var result = await ShellCallAsync("Bash", command);

        if (expected == "allow") result.AssertPreToolUseAllowed();
        else if (expected == "protected") Assert.StartsWith(ProtectedRefusal, result.AssertPreToolUseDenied());
        else AssertOffLimits(result.AssertPreToolUseDenied(), expected["off-limits ".Length..]);
    }
}
