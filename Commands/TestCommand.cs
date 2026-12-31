namespace DynaDocs.Commands;

using System.CommandLine;
using System.ComponentModel;
using System.Diagnostics;
using DynaDocs.Services;
using DynaDocs.Utils;

public static class TestCommand
{
    internal const string NotInstalled = $"dydo test: {DytestInstall.Missing}";

    public static Command Create()
    {
        var command = new ForwardedCommand("test", "Run tests through DYTEST: dydo test ARGS runs dytest run ARGS");
        command.Subcommands.Add(new ForwardedCommand("gate", "Run DYTEST's gate: dytest gate ARGS"));
        command.Subcommands.Add(new ForwardedCommand("dashboard", "Open DYTEST's dashboard: dytest dashboard ARGS"));
        return command;
    }

    internal static bool IsInvocation(string[] args) => args.Length > 0 && args[0] == "test";

    internal static async Task<int> ExecuteAsync(IReadOnlyList<string> arguments)
    {
        if (InstalledProgram.Find("dytest") is not { } dytest)
        {
            Console.Error.WriteLine(NotInstalled);
            return ExitCodes.ToolError;
        }

        var start = new ProcessStartInfo(dytest) { UseShellExecute = false };
        var verbIsDytests = arguments.Count > 0 && arguments[0] is "gate" or "dashboard";
        if (!verbIsDytests)
            start.ArgumentList.Add("run");
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);

        Process process;
        try
        {
            process = Process.Start(start)!;
        }
        catch (Win32Exception error)
        {
            Console.Error.WriteLine($"dydo test: {error.Message}");
            return ExitCodes.ToolError;
        }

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
