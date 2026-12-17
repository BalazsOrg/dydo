namespace DynaDocs.Tests.Integration.GuardShell;

using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// Programs a shell command hands to an interpreter whole, so the command text never shows their
/// file operations: inline interpreter code, and any interpreter but Python reading its program
/// from stdin (dydo/understand/guard-system-bash.md Layer 2 part 1; guard-system-paths.md, "A shell
/// command is checked by the file operations its text names"; dydo/files-off-limits.md).
/// </summary>
[Collection("Integration")]
public sealed class GuardShellInlineCodeTests : GuardHookCaseBase
{
    // The code touches no file at all, so only the inline rule can refuse it.
    [Theory]
    [Trait("Job", "contract: guard-system-bash.md part 1 and guard-system-paths.md inline interpreter code (python -c, node -e, ruby -e, perl -e, php -r) is refused outright, whatever it touches")]
    [InlineData("Bash", "python -c 'print(1)'")]
    [InlineData("Bash", "python3 -c \"import sys\"")]
    [InlineData("Bash", "python -u -c 'print(1)'")]
    [InlineData("Bash", "node -e 'console.log(1)'")]
    [InlineData("Bash", "ruby -e 'puts 1'")]
    [InlineData("Bash", "perl -e 'print 1'")]
    [InlineData("Bash", "php -r 'echo 1;'")]
    [InlineData("Bash", "echo start && node -e 'console.log(1)'")]
    [InlineData("PowerShell", "python -c 'print(1)'")]
    [InlineData("PowerShell", "node -e 'console.log(1)'")]
    [InlineData("Bash", "ruby -e 'puts 1'", "wkr-1")]
    public async Task InlineInterpreterCode_IsRefusedOnEveryAttempt(string tool, string command, string? agentId = null)
    {
        await InitProjectAsync();

        for (var attempt = 0; attempt < 2; attempt++)
            (await GuardWithStdinAsync(Hook(tool, new { command }, agentId))).AssertPreToolUseDenied();
    }

    // The must-pass twins: the same interpreters with a script file, a version flag or a mention.
    [Theory]
    [Trait("Job", "contract: guard-system-paths.md only inline code is refused; an interpreter running a script file is not stopped")]
    [InlineData("python tools/gen.py")]
    [InlineData("python3 -u tools/run.py --stack dotnet")]
    [InlineData("node app.js")]
    [InlineData("node --version")]
    [InlineData("ruby script.rb")]
    [InlineData("perl script.pl")]
    [InlineData("php script.php")]
    [InlineData("python --version")]
    [InlineData("git commit -m \"refuse inline code\"")]
    public async Task ScriptFileOrVersionFlag_Passes(string command)
    {
        await InitProjectAsync();

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }

    // Old inquisition rows whose inputs no contract row above carries.
    [Theory]
    [Trait("Job", "trap: guard inquisition finding 2, inline interpreter code hid its file operations behind a runner, a flag variant or a secret read")]
    [InlineData("uv run python -c 'print(1)'")]
    [InlineData("perl -E 'say 1'")]
    [InlineData("ruby -e \"File.read('secrets.json')\"")]
    [InlineData("php -r \"file_get_contents('secrets.json');\"")]
    public async Task InquisitionInlineCode_IsRefusedOnEveryAttempt(string command)
    {
        await InitProjectAsync();

        for (var attempt = 0; attempt < 2; attempt++)
            (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseDenied();
    }

    // Any interpreter but Python reading a harmless program from stdin: no blanket refusal.
    [Theory]
    [Trait("Job", "contract: guard-system-paths.md any other interpreter reading a program from stdin gets no blanket refusal")]
    [InlineData("Bash", "node - <<'EOF'\nconsole.log(1)\nEOF")]
    [InlineData("Bash", "cat tool.js | node")]
    [InlineData("Bash", "ruby <<'EOF'\nputs 1\nEOF")]
    [InlineData("Bash", "perl < prog.pl")]
    [InlineData("Bash", "printf 'print 1' | perl")]
    [InlineData("PowerShell", "Get-Content tool.js | node")]
    public async Task OtherInterpreterOnStdin_Passes(string tool, string command)
    {
        await InitProjectAsync();

        (await GuardWithStdinAsync(Hook(tool, new { command }))).AssertPreToolUseAllowed();
    }

    // Its program is not followed, but its line and body are still read as shell text: perl's
    // '>' reads as a redirection, so the body writes a file it cannot name for certain.
    [Fact]
    [Trait("Job", "contract: guard-system-paths.md an other interpreter's stdin body is still read as shell text: a perl body with open F, '>', 'notes.md' is refused as an unverifiable write")]
    public async Task PerlBodyReadAsShellText_IsRefusedAsAnUnverifiableWrite()
    {
        await InitProjectAsync();
        const string command = "perl <<'EOF'\nopen F, '>', 'notes.md';\nprint F \"x\";\nEOF";

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var reason = (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseDenied();
            Assert.Contains("verif", reason, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("stdin", reason, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    [Trait("Job", "contract: guard-system-paths.md a node - body calling writeFileSync is not followed and passes with a warning")]
    public async Task NodeBodyWritingAFile_PassesWithAWarning()
    {
        await InitProjectAsync();
        const string command = "node - <<'EOF'\nrequire('fs').writeFileSync('notes.md', 'x')\nEOF";

        var result = await GuardWithStdinAsync(Bash(command));

        result.AssertPreToolUseAllowed();
        Assert.Contains("WARNING:", result.Stderr);
    }
}
