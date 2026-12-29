namespace DynaDocs.Tests.Machine;

using System.Diagnostics;
using DynaDocs.Tests.EndToEnd;

/// <summary>
/// <c>dydo completions &lt;shell&gt;</c> and the static command tree its scripts complete (DR 015). The
/// bash script is run in bash, with <c>dydo</c> on PATH as the built CLI, the way a user's tab key
/// runs it. zsh and PowerShell are not on every runner, so their scripts are read for the command they
/// register and the completion call they make.
/// </summary>
[Collection("Integration")]
public sealed class CompletionsTests : IClassFixture<EndToEndFixture>, IDisposable
{
    private readonly MachineIsolation _machine = new("dydo-completions-");
    private readonly EndToEndFixture _cli;

    public CompletionsTests(EndToEndFixture cli) => _cli = cli;

    public void Dispose() => _machine.Dispose();

    [Theory]
    [InlineData("bash", "complete -F _dydo_completions dydo")]
    [InlineData("zsh", "compdef _dydo_completions dydo")]
    [InlineData("powershell", "Register-ArgumentCompleter -CommandName dydo -Native -ScriptBlock {")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo completions, each documented shell gets a script that completes dydo through the command dydo registers")]
    public void Completions_EachShell_RegistersDydoAndCallsTheCompletionCommand(string shell, string registration)
    {
        var (code, stdout, stderr) = DydoCli.Run("completions", shell);

        Assert.Equal((0, ""), (code, stderr));
        Assert.Contains(registration, stdout.Split('\n', StringSplitOptions.TrimEntries));
        Assert.Contains("dydo _complete ", stdout);
        Assert.Equal(0, DydoCli.Run("_complete", "1", "dydo").Code);
    }

    [Fact]
    [Trait("Job", "contract: dydo-commands-utilities.md Exit Codes, a shell dydo completions does not support is a tool error, exit 2, with no script")]
    public void Completions_AnUnsupportedShell_IsExitTwoWithNoScript()
    {
        var (code, stdout, stderr) = DydoCli.Run("completions", "fish");

        Assert.Equal(2, code);
        Assert.Equal("", stdout);
        Assert.Contains("fish", stderr);
    }

    // COMP_WORDS and COMP_CWORD as bash sets them when the tab key is pressed on the last word.
    [SkippableTheory]
    [InlineData("check", "dydo", "che")]
    [InlineData("claude codex", "dydo", "init", "c")]
    [InlineData("all", "dydo", "init", "a")]
    [InlineData("zsh", "dydo", "completions", "z")]
    [InlineData("bash", "dydo", "completions", "b")]
    [InlineData("stats", "dydo", "graph", "")]
    [Trait("Job", "contract: DR 015 the bash completion script completes the static command tree, commands then their documented values")]
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    public void BashScript_CompletesTheWordUnderTheCursor(string expected, params string[] words)
    {
        Skip.If(OperatingSystem.IsWindows(), "The dydo stub on PATH is a Unix shell script.");
        Assert.Equal(expected.Split(' '), Complete(words));
    }

    // The documented top-level commands, less the two DYD-1227 records completion lacks (mode,
    // statechart); an offered word that is no command (DYD-1523's complete) is that ticket's row.
    private const string TopLevel =
        "init adopt check fix index graph guard map survey archive clean pr-ready token-limit merge validate code-check test usage completions version help";

    [Theory]
    [InlineData(TopLevel, false, "1", "dydo", "")]
    [InlineData("claude codex all none", true, "2", "dydo", "init", "")]
    [InlineData("bash zsh powershell", true, "2", "dydo", "completions", "")]
    [InlineData("branch worktree clean list restore", true, "2", "dydo", "archive", "")]
    [InlineData("stats", true, "2", "dydo", "graph", "")]
    [InlineData("gate dashboard", true, "2", "dydo", "test", "")]
    [Trait("Job", "contract: DR 015 and dydo-commands.md completion offers the subset of documented commands listed in TopLevel, and exactly the documented values after init, completions, archive, graph and test")]
    public void CompletionCommand_OffersTheDocumentedCommandsAndValues(string expected, bool exact, params string[] call)
    {
        var (code, stdout, _) = DydoCli.Run(["_complete", .. call]);
        var offered = stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(0, code);
        if (exact)
            Assert.Equal(expected.Split(' ').Order(StringComparer.Ordinal), offered.Order(StringComparer.Ordinal));
        else
            Assert.All(expected.Split(' '), command => Assert.Contains(command, offered));
    }

    // _complete takes the 0-based index of the word under the cursor, then every word, dydo first.
    // zsh's CURRENT is 1-based; PowerShell's index is the last word's, one more after a trailing space.
    [Theory]
    [InlineData("zsh", "completions=(\"${(@f)$(dydo _complete \"$((CURRENT-1))\" \"${words[@]}\" 2>/dev/null)}\")")]
    [InlineData("powershell", "$position = $words.Count - 1")]
    [InlineData("powershell", "if ($cmdText[-1] -eq ' ') { $position++ }")]
    [InlineData("powershell", "$completions = & dydo _complete $position @words 2>$null")]
    [Trait("Job", "contract: dydo-commands-utilities.md dydo completions, the zsh and PowerShell scripts hand _complete the 0-based cursor index and every word; read at the output, since neither shell runs on every runner")]
    public void ZshAndPowerShellScripts_PassTheCursorIndexAndTheWords(string shell, string line)
    {
        var (code, stdout, _) = DydoCli.Run("completions", shell);

        Assert.Equal(0, code);
        Assert.Contains(line, stdout.Split('\n', StringSplitOptions.TrimEntries));
    }

    // Sources the script dydo prints, then calls its function as bash's completion would.
    [System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
    private string[] Complete(string[] words)
    {
        var bin = _machine.Folder("bin");
        var stub = Path.Combine(bin, "dydo");
        File.WriteAllText(stub, $"#!/bin/sh\nexec dotnet '{_cli.DllPath}' \"$@\"\n");
        File.SetUnixFileMode(stub, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var script = Path.Combine(_machine.Scratch, "dydo-completion.bash");
        File.WriteAllText(script, DydoCli.Run("completions", "bash").Stdout);
        var start = new ProcessStartInfo("bash")
        {
            WorkingDirectory = _machine.Scratch,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in new[] { "--noprofile", "--norc", "-c",
                     "source \"$0\" && COMP_WORDS=(\"${@:2}\") && COMP_CWORD=$1 && _dydo_completions && printf '%s\\n' \"${COMPREPLY[@]}\"",
                     script, (words.Length - 1).ToString(System.Globalization.CultureInfo.InvariantCulture) })
            start.ArgumentList.Add(argument);
        foreach (var word in words)
            start.ArgumentList.Add(word);
        start.Environment["PATH"] = bin + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");
        start.Environment.Remove("BASH_ENV"); // a startup file bash -c runs despite --norc
        start.Environment.Remove("ENV");
        using var bash = Process.Start(start)!;
        var stdout = bash.StandardOutput.ReadToEndAsync();
        var stderr = bash.StandardError.ReadToEnd();
        bash.WaitForExit();
        Assert.True(bash.ExitCode == 0, $"bash exited {bash.ExitCode}: {stderr}");
        return stdout.Result.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }
}
