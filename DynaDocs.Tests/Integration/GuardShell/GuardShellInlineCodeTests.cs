namespace DynaDocs.Tests.Integration.GuardShell;

using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardShellInlineCodeTests : GuardHookCaseBase
{
    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 1 and guard-system-paths.md inline interpreter code (python -c, node -e, ruby -e, perl -e, php -r) is refused outright, whatever it touches")]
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

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md only inline code is refused: an interpreter given a script file or a version flag runs no inline code and passes")]
    [Trait("Job", "contract: guard-system-paths.md only inline code is refused: an interpreter given a script file or a version flag runs no inline code and passes")]
    [InlineData("python tools/gen.py")]
    [InlineData("python3 -u tools/run.py --stack dotnet")]
    [InlineData("node app.js")]
    [InlineData("node --version")]
    [InlineData("ruby script.rb")]
    [InlineData("perl script.pl")]
    [InlineData("php script.php")]
    [InlineData("python --version")]
    public async Task ScriptFileOrVersionFlag_Passes(string command)
    {
        await InitProjectAsync();

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("inline interpreter code hid its file operations behind a runner, a flag variant or a secret read")]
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

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md any other interpreter reading a program from stdin gets no blanket refusal")]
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

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md an other interpreter's stdin body is still read as shell text: a perl body with open F, '>', 'notes.md' is refused as an unverifiable write")]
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
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md a node - body calling writeFileSync is not followed and passes with a warning")]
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
