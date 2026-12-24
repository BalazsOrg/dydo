namespace DynaDocs.Services.Merge;

using System.ComponentModel;
using System.Diagnostics;
using System.Text;

/// <summary>Runs the installed <c>dytest</c> without a shell, and without an inherited <c>GIT_*</c> variable that could point it at another repository.</summary>
internal static class DytestProcess
{
    private static readonly UTF8Encoding Utf8 = new(false);

    /// <returns>The answer, or null when no <c>dytest</c> is on PATH.</returns>
    public static DytestReply? Run(string directory, IReadOnlyList<string> arguments)
    {
        var start = new ProcessStartInfo("dytest", arguments)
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
        const int fileNotFound = 2;
        try
        {
            using var process = Process.Start(start)!;
            process.StandardInput.Close();
            var error = process.StandardError.ReadToEndAsync();
            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            return new DytestReply(process.ExitCode, output, error.Result.Trim());
        }
        catch (Win32Exception error) when (error.NativeErrorCode == fileNotFound)
        {
            return null;
        }
        catch (Win32Exception error)
        {
            return new DytestReply(-1, "", $"dytest could not start: {error.Message}");
        }
    }
}
