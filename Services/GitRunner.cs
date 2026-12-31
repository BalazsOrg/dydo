namespace DynaDocs.Services;

using System.ComponentModel;
using System.Diagnostics;
using DynaDocs.Utils;

internal static class GitRunner
{
    public static GitResult Run(string workingDirectory, params string[] arguments) =>
        Finish(() => StartInfo(workingDirectory, new Dictionary<string, string>(), inheritGitVariables: true, arguments), "");

    public static GitResult RunAsWritten(string workingDirectory, params string[] arguments) =>
        Finish(() => StartInfo(workingDirectory, AsWritten(), inheritGitVariables: true, arguments), "");

    public static IReadOnlyDictionary<string, string> AsWritten() => new Dictionary<string, string>
    {
        ["GIT_NO_REPLACE_OBJECTS"] = "1",
        ["GIT_GRAFT_FILE"] = Path.Combine(InstalledProgram.Require("git"), "no-grafts"),
    };

    public static void ForgetTheCallersRepository()
    {
        foreach (var name in new[] { "GIT_DIR", "GIT_WORK_TREE", "GIT_COMMON_DIR", "GIT_INDEX_FILE", "GIT_OBJECT_DIRECTORY", "GIT_ALTERNATE_OBJECT_DIRECTORIES", "GIT_NAMESPACE", "GIT_PREFIX" })
            Environment.SetEnvironmentVariable(name, null);
    }

    public static GitResult RunIsolated(string workingDirectory, IReadOnlyDictionary<string, string> environment, params string[] arguments) =>
        RunIsolatedWithInput(workingDirectory, environment, "", arguments);

    public static GitResult RunIsolatedWithInput(string workingDirectory, IReadOnlyDictionary<string, string> environment, string input, string[] arguments) =>
        Finish(() => StartInfo(workingDirectory, environment, inheritGitVariables: false, arguments), input);

    internal static GitResult RunRemote(string workingDirectory, IReadOnlyDictionary<string, string> environment, bool inheritGitVariables,
        TimeSpan? limit, string[] arguments) =>
        Finish(() => StartInfo(workingDirectory, environment, inheritGitVariables, arguments), "", limit);

    internal static ProcessStartInfo IsolatedStartInfo(string workingDirectory, IReadOnlyDictionary<string, string> environment,
        params string[] arguments) =>
        StartInfo(workingDirectory, environment, inheritGitVariables: false, arguments);

    internal static GitResult Finish(Func<ProcessStartInfo> start, string input, TimeSpan? limit = null)
    {
        ProcessStartInfo ready;
        try
        {
            ready = start();
        }
        catch (Exception ex)
        {
            return GitResult.CouldNotStart(ex.Message);
        }

        try
        {
            using var process = Process.Start(ready)!;
            var error = process.StandardError.ReadToEndAsync();
            var fed = Feed(process.StandardInput, input);
            using var output = new MemoryStream();
            var copied = process.StandardOutput.BaseStream.CopyToAsync(output);
            if (limit is { } most && Task.WaitAny([Task.WhenAll(copied, error)], most) < 0)
            {
                Stop(process);
                return GitResult.NoAnswer(most);
            }

            copied.GetAwaiter().GetResult();
            process.WaitForExit();
            fed.Wait();
            return new GitResult(process.ExitCode, output.ToArray(), error.Result.Trim());
        }
        catch (Win32Exception ex)
        {
            return Directory.Exists(ready.WorkingDirectory) ? GitResult.CouldNotStart(ex.Message) : GitResult.NoFolder(ready.WorkingDirectory);
        }
    }

    // QUIRK(Git): a program it started, such as ssh, holds the same pipes and lives on when only git is stopped.
    private static void Stop(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is AggregateException or Win32Exception or InvalidOperationException)
        {
        }
    }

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

    internal static void RemoveGitVariables(IDictionary<string, string?> environment)
    {
        foreach (var name in environment.Keys.Where(name => name.StartsWith("GIT_", StringComparison.OrdinalIgnoreCase)).ToList())
            environment.Remove(name);
    }
}
