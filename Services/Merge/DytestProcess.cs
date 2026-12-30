namespace DynaDocs.Services.Merge;

using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using DynaDocs.Utils;

/// <summary>
/// Runs the installed <c>dytest</c>, never one the checkout holds, without a shell and without an inherited
/// <c>GIT_*</c> variable that could point it at another repository.
/// </summary>
internal static class DytestProcess
{
    // The query took under 10 seconds on dydo itself; it builds nothing and runs no test.
    private static readonly TimeSpan Limit = TimeSpan.FromMinutes(10);

    private static readonly UTF8Encoding Utf8 = new(false);

    /// <returns>The answer, or null when no <c>dytest</c> is on PATH.</returns>
    public static DytestReply? Run(string directory, IReadOnlyList<string> arguments) => Run(directory, arguments, Limit);

    internal static DytestReply? Run(string directory, IReadOnlyList<string> arguments, TimeSpan limit)
    {
        if (InstalledProgram.Find("dytest") is not { } dytest)
            return null;
        var start = new ProcessStartInfo(dytest, arguments)
        {
            WorkingDirectory = directory,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
            CreateNoWindow = true
        };
        GitRunner.RemoveGitVariables(start.Environment);
        try
        {
            using var process = Process.Start(start)!;
            process.StandardInput.Close();
            var error = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEndAsync();
            // The pipes too: a child that outlives dytest can hold them open.
            if (Task.WhenAll(output, error, process.WaitForExitAsync()).Wait(limit))
                return new DytestReply(process.ExitCode, output.Result, error.Result.Trim());
            Stop(process);
            return new DytestReply(DytestReply.NoAnswer, "", $"dytest gave no whole answer within {limit.TotalSeconds:0} seconds");
        }
        catch (Win32Exception error)
        {
            return new DytestReply(DytestReply.NoAnswer, "", $"dytest could not start: {error.Message}");
        }
    }

    // QUIRK(DYTEST): a child may be the one daemon that all work on this machine shares, so only dytest itself is stopped.
    private static void Stop(Process process)
    {
        try
        {
            process.Kill();
        }
        catch (InvalidOperationException)
        {
            // It ended by itself; only its pipes were held.
        }
    }
}
