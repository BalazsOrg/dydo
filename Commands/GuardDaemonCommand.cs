namespace DynaDocs.Commands;

using System.CommandLine;
using DynaDocs.Services.GuardClient;
using DynaDocs.Services.GuardDaemon;
using DynaDocs.Services.Hooks;
using DynaDocs.Utils;

/// <summary>
/// <c>dydo guard daemon</c>, hidden: the warm daemon that answers guard calls (DR 075 §8). The guard
/// client starts it; it is no command for people.
/// </summary>
public static class GuardDaemonCommand
{
    public static Command Create()
    {
        var directoryOption = new Option<string?>("--dir")
        {
            Description = "The endpoint's directory; this user's own by default"
        };

        var idleOption = new Option<int>("--idle-seconds")
        {
            Description = "Exit after this many seconds without a call",
            DefaultValueFactory = _ => (int)GuardDaemonServer.DefaultIdleTimeout.TotalSeconds
        };

        var stuckOption = new Option<int>("--stuck-seconds")
        {
            Description = "Retire once one call has run this many seconds",
            DefaultValueFactory = _ => (int)GuardDaemonServer.DefaultStuckBudget.TotalSeconds
        };

        var command = new Command("daemon", "Answer guard calls from one warm process") { Hidden = true };
        command.Options.Add(directoryOption);
        command.Options.Add(idleOption);
        command.Options.Add(stuckOption);
        command.SetAction((parseResult, stop) =>
            RunAsync(parseResult.GetValue(directoryOption), parseResult.GetValue(idleOption), parseResult.GetValue(stuckOption), stop));
        return command;
    }

    private static async Task<int> RunAsync(string? directory, int idleSeconds, int stuckSeconds, CancellationToken stop)
    {
        // The guard tells a hook call from a terminal by whether stdin is redirected (KeyAvailable
        // throws only then); in a daemon reading a terminal, every call would read as a terminal's.
        if (!Console.IsInputRedirected)
        {
            Console.Error.WriteLine("dydo guard daemon: run it with standard input redirected, as the guard client starts it.");
            return ExitCodes.ToolError;
        }

        if (idleSeconds <= 0 || stuckSeconds <= 0)
        {
            Console.Error.WriteLine($"dydo guard daemon: {(idleSeconds <= 0 ? "--idle-seconds" : "--stuck-seconds")} must be a positive whole number.");
            return ExitCodes.ToolError;
        }

        var endpoint = directory == null ? GuardDaemonEndpoint.ForUser() : new GuardDaemonEndpoint(directory);
        return await GuardDaemonServer.RunAsync(endpoint, TimeSpan.FromSeconds(idleSeconds), TimeSpan.FromSeconds(stuckSeconds),
            AnswerAsync, Console.Error, stop);
    }

    // A skill-comment check abandoned at its deadline still runs after the reply. A fresh process ends
    // it by exiting, so the daemon retires rather than let it meet the next call. A call the daemon gives
    // up as stuck has its hooks' processes stopped before the daemon exits.
    private static async Task<GuardOutcome> AnswerAsync(GuardCall call, CancellationToken abandoned)
    {
        using var stopping = abandoned.Register(HookProcesses.StopAll);
        return new(await GuardInvocation.RunAsync(call, GuardCommand.RunAsMainAsync), Retire: GuardCommand.LeftWorkRunning);
    }
}
