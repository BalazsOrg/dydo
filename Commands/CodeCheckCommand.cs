namespace DynaDocs.Commands;

using System.ComponentModel;
using System.Diagnostics;
using System.CommandLine;
using DynaDocs.Services;
using DynaDocs.Utils;

/// <summary>
/// <c>dydo code-check</c>: run the project's own check runner, the one <c>testing.runner</c> in its dydo.json
/// names. <c>dydo gap-check</c> is its compatibility alias through 4.0.0 (DYD-1373): the same run, hidden from
/// help and completion, whose errors keep the old name so scripts that read them still work. Program.cs runs
/// either before the command tree parses, so every argument, <c>--help</c> included, belongs to the runner.
/// </summary>
public static class CodeCheckCommand
{
    private const string Name = "code-check";
    private const string CompatibilityAlias = "gap-check";

    public static Command Create() => Forwarding(Name);

    public static Command CreateAlias()
    {
        var command = Forwarding(CompatibilityAlias);
        command.Hidden = true;
        return command;
    }

    private static Command Forwarding(string spelling)
    {
        var command = new Command(spelling, "Run the project's configured check runner") { TreatUnmatchedTokensAsErrors = false };
        command.SetAction((parseResult, cancellationToken) => ExecuteAsync(
            spelling, [.. parseResult.Tokens.Skip(1).Select(token => token.Value)], Environment.CurrentDirectory, cancellationToken));
        return command;
    }

    /// <summary>dydo's whole command line is this command under either spelling, which Program.cs hands over unparsed.</summary>
    internal static bool IsInvocation(string[] args) => args.Length > 0 && args[0] is Name or CompatibilityAlias;

    /// <param name="spelling">The name the caller typed, which prefixes every error.</param>
    internal static async Task<int> ExecuteAsync(
        string spelling,
        IReadOnlyList<string> callerArguments,
        string startPath,
        CancellationToken cancellationToken)
    {
        string? absoluteConfigPath = null;
        try
        {
            var configService = new ConfigService();
            var configPath = configService.FindConfigFile(startPath);
            if (configPath == null)
                return Error(spelling, $"dydo.json testing.runner is required; no dydo.json was found from {Path.GetFullPath(startPath)}.");

            absoluteConfigPath = Path.GetFullPath(configPath);
            var config = configService.LoadConfigStrict(startPath)!;
            var runner = config.Testing?.Runner;
            if (runner == null)
                return Error(spelling, $"dydo.json testing.runner is required in {absoluteConfigPath}.");
            var configDirectory = Path.GetDirectoryName(absoluteConfigPath)!;
            var runnerPath = Path.GetFullPath(runner[0], configDirectory);
            var start = new ProcessStartInfo
            {
                WorkingDirectory = configDirectory,
                UseShellExecute = false
            };
            foreach (var argument in runner.Skip(1))
                start.ArgumentList.Add(argument);
            foreach (var argument in callerArguments)
                start.ArgumentList.Add(argument);

            Process? process;
            try
            {
                var advice = File.Exists(runnerPath) ? $"; to run the project's own file, write ./{runner[0]}" : "";
                start.FileName = IsExplicitPath(runner[0]) ? runnerPath : InstalledProgram.Require(runner[0], advice);
                process = Process.Start(start);
            }
            catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException)
            {
                return Error(spelling, $"dydo.json testing.runner could not start {runnerPath} from {absoluteConfigPath}: {ex.Message}");
            }

            if (process == null)
                return Error(spelling, $"dydo.json testing.runner could not start {runnerPath} from {absoluteConfigPath}.");

            using (process)
            {
                try
                {
                    await process.WaitForExitAsync(cancellationToken);
                    return process.ExitCode;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        process.Kill(entireProcessTree: true);
                    }
                    catch (InvalidOperationException) when (process.HasExited)
                    {
                    }

                    await process.WaitForExitAsync(CancellationToken.None);
                    return Error(spelling, $"dydo.json testing.runner was cancelled after starting {runnerPath} from {absoluteConfigPath}.");
                }
            }
        }
        catch (InvalidDataException ex)
        {
            return Error(spelling, $"dydo.json testing.runner is invalid in {absoluteConfigPath ?? "the selected configuration"}: {ex.Message}");
        }
        catch (IOException ex)
        {
            return Error(spelling, $"dydo.json testing.runner could not read {absoluteConfigPath ?? "the selected configuration"}: {ex.Message}");
        }
        catch (UnauthorizedAccessException ex)
        {
            return Error(spelling, $"dydo.json testing.runner could not read {absoluteConfigPath ?? "the selected configuration"}: {ex.Message}");
        }
        catch (ArgumentException ex)
        {
            return Error(spelling, $"dydo.json testing.runner could not resolve the start or runner path: {ex.Message}");
        }
    }

    private static bool IsExplicitPath(string executable) =>
        Path.IsPathRooted(executable)
        || executable.StartsWith(".", StringComparison.Ordinal)
        || executable.Contains(Path.DirectorySeparatorChar)
        || executable.Contains(Path.AltDirectorySeparatorChar);

    private static int Error(string spelling, string message)
    {
        Console.Error.WriteLine($"{spelling}: {message}");
        return ExitCodes.ToolError;
    }
}
