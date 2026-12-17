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
    [Theory]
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
        Assert.Equal(expected.Split(' '), Complete(words));
    }

    [Fact]
    [Trait("Job", "contract: DR 015 and dydo-commands.md completion offers the documented top-level commands")]
    public void CompletionCommand_OffersTheDocumentedTopLevelCommands()
    {
        var (code, stdout, _) = DydoCli.Run("_complete", "1", "dydo", "");
        var offered = stdout.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(0, code);
        Assert.All(new[] { "check", "fix", "index", "init", "graph", "validate", "completions", "clean", "merge", "archive", "version", "help" },
            command => Assert.Contains(command, offered));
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
        using var bash = Process.Start(start)!;
        var stdout = bash.StandardOutput.ReadToEndAsync();
        var stderr = bash.StandardError.ReadToEnd();
        bash.WaitForExit();
        Assert.True(bash.ExitCode == 0, $"bash exited {bash.ExitCode}: {stderr}");
        return stdout.Result.Split('\n', StringSplitOptions.RemoveEmptyEntries);
    }
}
