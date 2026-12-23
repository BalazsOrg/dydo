namespace DynaDocs.Commands;

using System.CommandLine;
using System.ComponentModel;
using System.Diagnostics;
using DynaDocs.Utils;

/// <summary>
/// <c>dydo test</c>, <c>dydo test gate</c> and <c>dydo test dashboard</c>: hand the caller's arguments to
/// <c>dytest run</c>, <c>dytest gate</c> and <c>dytest dashboard</c>. The child inherits the console, so its
/// stdout and stderr reach the caller unchanged, and its exit code is dydo's. dydo adds no gate
/// configuration and no fallback runner: without <c>dytest</c> on PATH it prints one line and exits 2
/// (DYD-3245). Program.cs runs it before the command tree parses, so every argument, <c>--help</c>
/// included, belongs to dytest; the tree registers it for help, completion and the worker lane.
/// </summary>
public static class TestCommand
{
    // dydo's DYTEST pin: the full tag URL DYTEST's install guide asks consumers to keep (DYD-3494).
    internal const string NotInstalled =
        "dydo test: DYTEST is not installed: no runnable dytest on PATH. Install the pinned v0.2.0 from github.com/BalazsOrg/dytest: pipx install --force 'git+https://github.com/BalazsOrg/dytest.git@v0.2.0' (see its docs/install.md).";

    public static Command Create()
    {
        var command = Forwarding("test", "Run tests through DYTEST: dydo test ARGS runs dytest run ARGS");
        command.Subcommands.Add(Forwarding("gate", "Run DYTEST's gate: dytest gate ARGS"));
        command.Subcommands.Add(Forwarding("dashboard", "Open DYTEST's dashboard: dytest dashboard ARGS"));
        return command;
    }

    // Every token after the word test is dytest's; the tree's own parse only has to let them through.
    private static Command Forwarding(string name, string description)
    {
        var command = new Command(name, description) { TreatUnmatchedTokensAsErrors = false };
        command.SetAction(parseResult => ExecuteAsync([.. parseResult.Tokens.Skip(1).Select(token => token.Value)]));
        return command;
    }

    /// <summary>dydo's whole command line is a <c>dydo test</c> call, which Program.cs hands over unparsed.</summary>
    internal static bool IsInvocation(string[] args) => args.Length > 0 && args[0] == "test";

    /// <param name="arguments">Everything after <c>dydo test</c>.</param>
    internal static async Task<int> ExecuteAsync(IReadOnlyList<string> arguments)
    {
        var start = new ProcessStartInfo("dytest") { UseShellExecute = false };
        var verbIsDytests = arguments.Count > 0 && arguments[0] is "gate" or "dashboard";
        if (!verbIsDytests)
            start.ArgumentList.Add("run");
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        const int fileNotFound = 2;
        Process? process;
        try
        {
            process = Process.Start(start);
        }
        catch (Win32Exception error) when (error.NativeErrorCode == fileNotFound)
        {
            process = null;
        }
        catch (Win32Exception error)
        {
            Console.Error.WriteLine($"dydo test: {error.Message}");
            return ExitCodes.ToolError;
        }

        if (process == null)
        {
            Console.Error.WriteLine(NotInstalled);
            return ExitCodes.ToolError;
        }

        // Ctrl+C reaches dytest itself, in the same process group; dydo stays to return its exit code.
        ConsoleCancelEventHandler stay = (_, eventArgs) => eventArgs.Cancel = true;
        Console.CancelKeyPress += stay;
        using (process)
        {
            try
            {
                await process.WaitForExitAsync();
                return process.ExitCode;
            }
            finally
            {
                Console.CancelKeyPress -= stay;
            }
        }
    }
}
