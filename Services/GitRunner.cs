namespace DynaDocs.Services;

using System.ComponentModel;
using System.Diagnostics;
using DynaDocs.Utils;

/// <summary>
/// Runs the installed git directly, without a shell, and never waits on a prompt. Optional locks are off, so a read
/// such as <c>git status</c> never rewrites an index to refresh its stat cache (a dry run changes nothing).
/// </summary>
internal static class GitRunner
{
    public static GitResult Run(string workingDirectory, params string[] arguments) =>
        Finish(() => StartInfo(workingDirectory, new Dictionary<string, string>(), inheritGitVariables: true, arguments), "");

    /// <summary>
    /// Drops the variables that tell git which repository, folder and index to use, for the rest of this process. Git sets them for
    /// a hook it runs, and a command started there that asks about another folder would get this one's answers (DYD-4873).
    /// </summary>
    public static void ForgetTheCallersRepository()
    {
        foreach (var name in new[] { "GIT_DIR", "GIT_WORK_TREE", "GIT_COMMON_DIR", "GIT_INDEX_FILE", "GIT_OBJECT_DIRECTORY", "GIT_ALTERNATE_OBJECT_DIRECTORIES", "GIT_NAMESPACE", "GIT_PREFIX" })
            Environment.SetEnvironmentVariable(name, null);
    }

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

    internal static GitResult Finish(Func<ProcessStartInfo> start, string input)
    {
        ProcessStartInfo ready;
        try
        {
            ready = start();
        }
        catch (Exception ex)
        {
            // Whatever goes wrong while git is looked for, the caller learns that git gave no answer: the guard lets a call
            // through on an exception it does not expect.
            return GitResult.CouldNotStart(ex.Message);
        }

        try
        {
            using var process = Process.Start(ready)!;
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
            // The system reports a missing folder and a missing program alike.
            return Directory.Exists(ready.WorkingDirectory) ? GitResult.CouldNotStart(ex.Message) : GitResult.NoFolder(ready.WorkingDirectory);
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
        var start = new ProcessStartInfo(InstalledProgram.Require("git"))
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
