namespace DynaDocs.Services.Hooks;

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;

/// <summary>
/// A hook in any language (DR 075 §8): a program run with the call's normalized JSON on stdin, in the
/// directory the call runs in (<see cref="HookPayload.Cwd"/>) and the call's environment, under its
/// budget. It answers on stdout (<see cref="HookAnswer.Parse"/>) and exits 0. A start that fails, a nonzero
/// exit, output that is no answer, or a run past the budget makes it broken; past the budget it is killed
/// with every process it started before the call returns.
/// </summary>
public sealed class ProcessHook(string name, string folder, IReadOnlyList<string> run, HookDeclaration declaration) : IHook
{
    private const int StderrTail = 300;

    private static readonly TimeSpan KillGrace = TimeSpan.FromSeconds(2);
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    public string Name => name;

    public HookDeclaration Declaration => declaration;

    public HookAnswer? Answer(HookPayload payload)
    {
        using var process = Start(payload);
        using var running = HookProcesses.Track(process);
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        var feeding = Feed(process.StandardInput, payload.Json);
        var finished = Task.WhenAll(stdout, stderr, process.WaitForExitAsync());
        var inBudget = false;
        try
        {
            inBudget = finished.Wait(declaration.Budget);
        }
        finally
        {
            if (!inBudget)
                Stop(process, Task.WhenAll(finished, feeding));
        }

        if (!inBudget)
            throw new HookFailedException($"it ran past its {declaration.BudgetSeconds} s budget, so it was stopped");

        if (process.ExitCode != 0)
            throw new HookFailedException($"it exited {process.ExitCode.ToString(CultureInfo.InvariantCulture)}{Tail(stderr.Result)}");
        return HookAnswer.Parse(stdout.Result);
    }

    private Process Start(HookPayload payload)
    {
        var start = new ProcessStartInfo(Resolve(run[0]))
        {
            WorkingDirectory = payload.Cwd,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardInputEncoding = Utf8,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
        };
        foreach (var word in run.Skip(1))
            start.ArgumentList.Add(Resolve(word));

        // After a C# plugin ran in the call, the call's own environment, PATH and directory, whatever the plugin left in the process.
        if (HookCall.Taken(payload) is { } call)
        {
            start.FileName = call.Resolve(start.FileName);
            start.Environment.Clear();
            foreach (var (variable, value) in call.Environment)
                start.Environment[variable] = value;
        }

        try
        {
            return Process.Start(start) ?? throw new HookFailedException("it did not start");
        }
        catch (Win32Exception ex)
        {
            throw new HookFailedException($"it could not start: {ex.Message}");
        }
    }

    // A word naming a file in the hook's folder runs as that file, wherever the call runs.
    private string Resolve(string word)
    {
        var local = Path.Combine(folder, word);
        return !Path.IsPathRooted(word) && File.Exists(local) ? Path.GetFullPath(local) : word;
    }

    private static Task Feed(StreamWriter stdin, string json) => Task.Run(() =>
    {
        try
        {
            stdin.Write(json);
            stdin.Close();
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            // A hook may answer without reading its input.
        }
    });

    // Whatever the kill meets, the reads, the input and the exit are waited for, and what outlives the
    // grace is left running.
    private static void Stop(Process process, Task work)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or AggregateException)
        {
            // It exited between the wait and the kill, or part of its tree could not be killed.
        }

        try
        {
            if (!work.Wait(KillGrace))
                AbandonedHookWork.Add(work);
        }
        catch (AggregateException)
        {
            // Killed: its pipes closed under the reads.
        }
    }

    private static string Tail(string stderr)
    {
        var text = stderr.Trim();
        if (text.Length > StderrTail)
            text = "..." + text[^StderrTail..];
        return text.Length == 0 ? "" : ": " + text;
    }
}
