namespace DynaDocs.Tests.Integration.GuardShell;

using DynaDocs.Tests.Integration.GuardHook;
using Dytest.TestTags;

[Collection("Integration")]
public sealed class GuardShellPythonStdinTests : GuardHookCaseBase
{
    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 1 a Python program on stdin (python - or py -, or python given no script while a heredoc, here-string, pipe or < feeds it) is refused, and the refusal points to the file tools or a script file and sends a protected change to the user")]
    [Trait("Job", "contract: guard-system-bash.md part 1 a Python program on stdin (python - or py -, or python given no script while a heredoc, here-string, pipe or < feeds it) is refused, and the refusal points to the file tools or a script file and sends a protected change to the user")]
    [InlineData("Bash", "python -")]
    [InlineData("Bash", "py -")]
    [InlineData("Bash", "py -3 - <<'EOF'\nprint(1)\nEOF")]
    [InlineData("Bash", "python3 -u -")]
    [InlineData("Bash", "python -X dev -")]
    [InlineData("Bash", "python <<'EOF'\nprint(1)\nEOF")]
    [InlineData("Bash", "python3 <<< 'print(1)'")]
    [InlineData("Bash", "echo 'print(1)' | python3")]
    [InlineData("Bash", "cat prog.py | python -u")]
    [InlineData("Bash", "python3 < prog.py")]
    [InlineData("Bash", "cat prog.py | sudo python3")]
    [InlineData("PowerShell", "@'\nprint(1)\n'@ | python -")]
    [InlineData("PowerShell", "Get-Content prog.py | python")]
    [InlineData("Bash", "cat prog.py | python3", "wkr-1")]
    [InlineData("Bash", "python - <<'EOF'\nprint(1)\nEOF", "wkr-1")]
    public async Task PythonProgramOnStdin_IsRefusedOnEveryAttempt(string tool, string command, string? agentId = null) =>
        await AssertStdinRefusal(Hook(tool, new { command }, agentId));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md the Python a runner's run subcommand starts is read by one shape: run is the first operand, Python the first after it, options before each, an option's value allowed")]
    [Trait("Job", "contract: guard-system-paths.md the Python a runner's run subcommand starts is read by one shape: run is the first operand, Python the first after it, options before each, an option's value allowed")]
    [InlineData("uv run python - <<'EOF'\nprint(1)\nEOF")]
    [InlineData("poetry run python3 -")]
    [InlineData("uv --directory tools run python -")]
    [InlineData("uv --directory run run python -")]
    [InlineData("printf 'print(1)' | uv run --with requests python")]
    [InlineData("cat x.py | pdm run python3 -u")]
    [InlineData("conda run -n env python3 -")]
    [InlineData("uv run -- python -")]
    [InlineData("uv run python < x.py")]
    public async Task PythonARunSubcommandStarts_IsRefused(string command) =>
        await AssertStdinRefusal(Bash(command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md the shape names no tool, so a fed python word another tool's run receives is refused")]
    [Trait("Job", "contract: guard-system-paths.md the shape names no tool, so a fed python word another tool's run receives is refused")]
    [InlineData("echo x | cargo run -- python")]
    [InlineData("printf x | npm run python")]
    public async Task FedPythonWordAnotherToolsRunReceives_IsRefused(string command) =>
        await AssertStdinRefusal(Bash(command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md a run subcommand whose Python takes a script or module, or whose first operand after run is not Python, passes")]
    [Trait("Job", "contract: guard-system-paths.md a run subcommand whose Python takes a script or module, or whose first operand after run is not Python, passes")]
    [InlineData("uv run python script.py")]
    [InlineData("uv run python -m pytest")]
    [InlineData("poetry run pytest")]
    [InlineData("uv run tools/gen.py python -")]
    [InlineData("printf 'x' | uv run python tools/gen.py")]
    [InlineData("uv --directory run run python tools/x.py")]
    [InlineData("uv --directory run run python -m pytest")]
    [InlineData("gh run list")]
    public async Task RunSubcommandLookAlike_Passes(string command)
    {
        await InitProjectAsync();

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 1 Python is read at command position or as the program a runner's run subcommand starts, so a python - that is another command's argument passes")]
    [Trait("Job", "contract: guard-system-bash.md part 1 Python is read at command position or as the program a runner's run subcommand starts, so a python - that is another command's argument passes")]
    [InlineData("echo example python -")]
    [InlineData("echo uv run python -")]
    public async Task PythonDashAsAnotherCommandsArgument_Passes(string command)
    {
        await InitProjectAsync();

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md an install (uv pip install ...) runs no Python program and meets no hard refusal; an install nudge may warn once")]
    [Trait("Job", "contract: guard-system-paths.md an install (uv pip install ...) runs no Python program and meets no hard refusal; an install nudge may warn once")]
    [InlineData("uv pip install python-dotenv")]
    [InlineData("pip install python-dateutil")]
    public async Task InstallNamingPython_IsNoHardRefusal(string command) =>
        await AssertNoHardRefusal(command);

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("look-alike, the first operand after run is a script, so the python - after it is that script's argument and meets no hard refusal")]
    [Trait("Job", "trap: DYD-509 look-alike, the first operand after run is a script, so the python - after it is that script's argument and meets no hard refusal")]
    public async Task ScriptARunSubcommandStartsWithPythonAfterIt_IsNoHardRefusal() =>
        await AssertNoHardRefusal("uv run --with=requests tools/gen.py python -");

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md a pipe feeds the first command of a ( ) or { } group and the inside of a $(...) or backtick substitution, quoted or not")]
    [Trait("Job", "contract: guard-system-paths.md a pipe feeds the first command of a ( ) or { } group and the inside of a $(...) or backtick substitution, quoted or not")]
    [InlineData("printf 'print(1)' | (python3)")]
    [InlineData("printf 'print(1)' | { python3; }")]
    [InlineData("echo \"$(printf 'print(1)' | python3)\"")]
    [InlineData("echo $(printf 'print(1)' | python3)")]
    [InlineData("echo \"`printf 'print(1)' | python3`\"")]
    public async Task PipeIntoAGroupOrSubstitution_IsRefused(string command) =>
        await AssertStdinRefusal(Bash(command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md the line is read as its shell reads it: a < inside a substitution feeds Python, and a comment after a real feed takes nothing away")]
    [Trait("Job", "contract: guard-system-paths.md the line is read as its shell reads it: a < inside a substitution feeds Python, and a comment after a real feed takes nothing away")]
    [InlineData("echo \"$(python3 < prog.py)\"")]
    [InlineData("printf 'print(1)' | python3 # feeds it")]
    public async Task FeedTheShellReads_IsRefused(string command) =>
        await AssertStdinRefusal(Bash(command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md a < or | in a comment or quoted text feeds nothing, and a quoted mention or data body runs no Python")]
    [Trait("Job", "contract: guard-system-paths.md a < or | in a comment or quoted text feeds nothing, and a quoted mention or data body runs no Python")]
    [InlineData("python # < input")]
    [InlineData("python # input | python")]
    [InlineData("echo \"cat x | python3\" > notes.md")]
    [InlineData("grep -n 'python -' notes.md")]
    [InlineData("git commit -m \"Refuse uv run python - on stdin\"")]
    [InlineData("cat > notes.md <<'EOF'\nuv run python - reads stdin\nEOF")]
    public async Task FeedOrPythonOnlyInACommentOrQuote_Passes(string command)
    {
        await InitProjectAsync();

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 1 nothing reads stdin when nothing feeds it: a bare python prompts")]
    [Trait("Job", "contract: guard-system-bash.md part 1 nothing reads stdin when nothing feeds it: a bare python prompts")]
    [InlineData("python")]
    [InlineData("python3 -q; echo done")]
    public async Task UnfedPython_Passes(string command)
    {
        await InitProjectAsync();

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 1 a command that only names python runs no Python program: command -v or -V looks it up, which and grep search for it, fed or not")]
    [Trait("Job", "contract: guard-system-bash.md part 1 a command that only names python runs no Python program: command -v or -V looks it up, which and grep search for it, fed or not")]
    [InlineData("command -v python3")]
    [InlineData("command -V python3")]
    [InlineData("printf x | command -v python3")]
    [InlineData("which python3")]
    [InlineData("ps aux | grep python")]
    public async Task CommandThatOnlyNamesPython_Passes(string command)
    {
        await InitProjectAsync();

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-bash.md part 1 xargs python3 gets its script from xargs, so the pipe into xargs feeds Python no program")]
    [Trait("Job", "contract: guard-system-bash.md part 1 xargs python3 gets its script from xargs, so the pipe into xargs feeds Python no program")]
    [InlineData("ls *.py | xargs python3")]
    [InlineData("ls *.py | xargs uv run python")]
    public async Task XargsSuppliesThePythonScript_Passes(string command)
    {
        await InitProjectAsync();

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Contract("guard-system-paths.md a Python given a script file or a module reads no program from stdin, even when something feeds it")]
    [Trait("Job", "contract: guard-system-paths.md a Python given a script file or a module reads no program from stdin, even when something feeds it")]
    [InlineData("python tools/gen.py < input.json")]
    [InlineData("printf x | python3 tools/gen.py")]
    [InlineData("cat data.json | python -m json.tool")]
    [InlineData("printf 'x' | (python3 tools/gen.py)")]
    [InlineData("echo \"$(python3 tools/gen.py)\"")]
    [InlineData("python tools/gen.py - out.txt")]
    [InlineData("python -W ignore tools/gen.py")]
    public async Task PythonWithAScriptOrModule_Passes(string command)
    {
        await InitProjectAsync();

        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a real session's Python program on stdin (a protected rewrite, declarations whose bodies say pass) is refused as a Python program on stdin")]
    [Trait("Job", "trap: DYD-406 GS-04/GS-05, a real session's Python program on stdin (a protected rewrite, declarations whose bodies say pass) is refused as a Python program on stdin")]
    [InlineData("Bash", GuardRetroCommands.Gs05ProtectedRewrite)]
    [InlineData("Bash", GuardRetroCommands.Gs05ProtectedRewrap)]
    [InlineData("PowerShell", GuardRetroCommands.Gs04PreflightDeclarations)]
    [InlineData("PowerShell", GuardRetroCommands.Gs04LightLanesDeclarations)]
    public async Task SessionProgramOnStdin_IsRefusedAsSuch(string tool, string command) =>
        await AssertStdinRefusal(Hook(tool, new { command }));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("Python fed inside a shell's command string or stdin, a nested group, an assignment's substitution or a |& pipe")]
    [Trait("Job", "trap: DYD-406 GS-05, Python fed inside a shell's command string or stdin, a nested group, an assignment's substitution or a |& pipe")]
    [InlineData("bash -c \"python - <<'EOF'\nprint(1)\nEOF\"")]
    [InlineData("bash -c \"cat prog.py | python3\"")]
    [InlineData("bash <<'EOF'\ncat prog.py | python3\nEOF")]
    [InlineData("x=$(cat prog.py | python3)")]
    [InlineData("cat prog.py |& python3")]
    [InlineData("printf 'print(1)' | ( ( python3 ) )")]
    public async Task PythonFedWhereAShellHidesIt_IsRefused(string command) =>
        await AssertStdinRefusal(Bash(command));

    [Fact]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("pythonw, the windowless Python launcher, reading its program from -")]
    [Trait("Job", "trap: DYD-406 GS-05, pythonw, the windowless Python launcher, reading its program from -")]
    public async Task PythonwDash_IsRefused() =>
        await AssertStdinRefusal(Bash("pythonw -"));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("the Python a run subcommand starts behind sudo, inside a shell's command string, or after an option whose value is python or run")]
    [Trait("Job", "trap: DYD-509, the Python a run subcommand starts behind sudo, inside a shell's command string, or after an option whose value is python or run")]
    [InlineData("sudo uv run python -")]
    [InlineData("bash -c \"cat x.py | uv run python\"")]
    [InlineData("uv run -p python3.12 python -")]
    [InlineData("uv --project run run python -")]
    [InlineData("poetry --directory run run python3 -")]
    [InlineData("uv --directory run run python < input.txt")]
    [InlineData("printf 'print(1)' | uv --directory run run python")]
    public async Task PythonARunSubcommandStartsBehindAWrapper_IsRefused(string command) =>
        await AssertStdinRefusal(Bash(command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("a line no shell reading can finish still refuses the python - its text names")]
    [Trait("Job", "trap: DYD-406 GS-05, a line no shell reading can finish still refuses the python - its text names")]
    [InlineData("echo 'python - <<EOF' | bash")]
    [InlineData("pwsh -EncodedCommand ZQBjAGgAbwA= # then python -")]
    public async Task UncertainLineNamingPythonDash_IsRefused(string command) =>
        await AssertStdinRefusal(Bash(command));

    [Theory]
    [Feature("dydo.guard.shell"), IntegrationTest(typeof(DynaDocs.Commands.GuardCommand)), Trap("pwsh ends a statement at a bare carriage return and closes a string at a typographic quote, so the python - after one runs")]
    [Trait("Job", "trap: DYD-641, pwsh ends a statement at a bare carriage return and closes a string at a typographic quote, so the python - after one runs")]
    [InlineData("echo x\rpython -")]
    [InlineData("echo \u2018a'; python -; \u2019b'")]
    public async Task PythonDashPwshRuns_IsRefused(string command) =>
        await AssertStdinRefusal(Hook("PowerShell", new { command }));

    private async Task AssertStdinRefusal(string payload)
    {
        await InitProjectAsync();

        for (var attempt = 0; attempt < 2; attempt++)
        {
            var reason = (await GuardWithStdinAsync(payload)).AssertPreToolUseDenied();
            Assert.Contains("file tools", reason, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("script file", reason, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("protected", reason, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("user", reason, StringComparison.OrdinalIgnoreCase);
        }
    }

    private async Task AssertNoHardRefusal(string command)
    {
        await InitProjectAsync();

        await GuardWithStdinAsync(Bash(command));
        (await GuardWithStdinAsync(Bash(command))).AssertPreToolUseAllowed();
    }
}
