namespace DynaDocs.Commands;

using System.CommandLine;
using DynaDocs.Services.GuardClient;
using DynaDocs.Services.GuardDaemon;
using DynaDocs.Services.Statechart;
using DynaDocs.Utils;

/// <summary>
/// <c>dydo guard client [--dir DIR] -- ARGV</c>, hidden: the guard client of DR 075 §8 hosted by dydo itself. It hands the
/// guard call ARGV to the user's daemon, starts this dydo's daemon when none answers, and falls back to the guard in this
/// process. Tests drive it as a host would; it is no command for people.
/// </summary>
public static class GuardClientCommand
{
    /// <summary>Adds DR 075 §8's two hidden halves to <c>dydo guard</c>: the daemon, and the client that starts it.</summary>
    public static void AddWithItsDaemon(Command guard)
    {
        guard.Subcommands.Add(GuardDaemonCommand.Create());
        guard.Subcommands.Add(Create());
    }

    private static Command Create()
    {
        var directoryOption = new Option<string?>("--dir")
        {
            Description = "The daemon endpoint's directory; this user's own by default"
        };

        var argvArgument = new Argument<string[]>("argv")
        {
            Description = "The guard call's arguments, after --",
            Arity = ArgumentArity.ZeroOrMore
        };

        var command = new Command("client", "Answer one guard call through the warm daemon") { Hidden = true };
        command.Options.Add(directoryOption);
        command.Arguments.Add(argvArgument);
        command.SetAction((parseResult, _) =>
            RunAsync(parseResult.GetValue(directoryOption), parseResult.GetValue(argvArgument) ?? []));
        return command;
    }

    private static Task<int> RunAsync(string? directory, string[] argv)
    {
        var endpoint = directory == null ? GuardDaemonEndpoint.ForUser() : new GuardDaemonEndpoint(directory);
        var dydo = StatechartExecutable.Current();
        string[] daemon = [.. dydo.ArgumentList, "guard", "daemon", .. directory == null ? [] : (string[])["--dir", endpoint.Directory]];
        var client = new GuardClient(endpoint, () => GuardDaemonLaunch.Start(dydo.FileName, daemon), InProcessAsync, GuardClientBudgets.Default);
        return GuardClientEntry.RunAsync(client, DydoVersion.Current, argv);
    }

    private static async Task<GuardAnswer> InProcessAsync(GuardCall call)
    {
        var reply = await GuardInvocation.RunAsync(call, GuardCommand.RunAsMainAsync);
        return reply.Status == GuardReplyStatus.Answered
            ? new GuardAnswer(reply.ExitCode, reply.Stdout, reply.Stderr)
            : throw new InvalidOperationException(reply.Stderr.Trim());
    }
}
