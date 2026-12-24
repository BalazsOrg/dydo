namespace DynaDocs.Services;

using System.ComponentModel;
using System.Diagnostics;
using DynaDocs.Utils;

/// <summary>
/// Runs the installed git, never one the checkout holds, without a shell, and never waits on a prompt. Optional locks are off, so a read
/// such as <c>git status</c> never rewrites an index to refresh its stat cache (a dry run changes nothing).
/// </summary>
internal static class GitRunner
{
    public static GitResult Run(string workingDirectory, params string[] arguments) =>
        Finish(() => StartInfo(workingDirectory, new Dictionary<string, string>(), inheritGitVariables: true, arguments), "");

    /// <summary>
    /// Runs git with every inherited <c>GIT_*</c> variable removed (config such as <c>GIT_CONFIG_COUNT</c> or
    /// <c>GIT_CONFIG_PARAMETERS</c>, repository paths, object directories) and <paramref name="environment"/> added.
    /// </summary>
    public static GitResult RunIsolated(string workingDirectory, IReadOnlyDictionary<string, string> environment, params string[] arguments) =>
        RunIsolatedWithInput(workingDirectory, environment, "", arguments);

    /// <summary><see cref="RunIsolated"/>, with <paramref name="input"/> on git's standard input.</summary>
    public static GitResult RunIsolatedWithInput(string workingDirectory, IReadOnlyDictionary<string, string> environment, string input, string[] arguments) =>
        Finish(() => StartInfo(workingDirectory, environment, inheritGitVariables: false, arguments), input);

    internal static ProcessStartInfo IsolatedStartInfo(string workingDirectory, IReadOnlyDictionary<string, string> environment,
        params string[] arguments) =>
        StartInfo(workingDirectory, environment, inheritGitVariables: false, arguments);

    private static GitResult Finish(Func<ProcessStartInfo> start, string input)
    {
        try
        {
            using var process = Process.Start(start())!;
            var error = process.StandardError.ReadToEndAsync();
            var fed = Feed(process.StandardInput, input);
            using var output = new MemoryStream();
            process.StandardOutput.BaseStream.CopyTo(output);
            process.WaitForExit();
            fed.Wait();
            return new GitResult(process.ExitCode, output.ToArray(), error.Result.Trim());
        }
        catch (Win32Exception ex)
        {
            return new GitResult(-1, [], $"git could not start: {ex.Message}");
        }
    }

    // git may answer while it still reads, so neither side waits for the other; one that ended early says why itself.
    private static async Task Feed(StreamWriter input, string text)
    {
        try
        {
            await using (input)
                await input.WriteAsync(text).ConfigureAwait(false);
        }
        catch (IOException)
        {
        }
    }

    private static ProcessStartInfo StartInfo(string workingDirectory, IReadOnlyDictionary<string, string> environment,
        bool inheritGitVariables, string[] arguments)
    {
        const int fileNotFound = 2;
        var git = InstalledProgram.Find("git") ?? throw new Win32Exception(fileNotFound, "no git on PATH");
        var start = new ProcessStartInfo(git)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            CreateNoWindow = true
        };
        if (!inheritGitVariables)
            RemoveGitVariables(start.Environment);
        start.Environment["GIT_TERMINAL_PROMPT"] = "0";
        start.Environment["GIT_OPTIONAL_LOCKS"] = "0";
        foreach (var (name, value) in environment)
            start.Environment[name] = value;
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        return start;
    }

    // A prefix, not a list, so variables a later git adds are covered too; case-insensitive, as Windows names are.
    internal static void RemoveGitVariables(IDictionary<string, string?> environment)
    {
        foreach (var name in environment.Keys.Where(name => name.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)).ToList())
            environment.Remove(name);
    }
}
