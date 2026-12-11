namespace DynaDocs.Services.Hooks;

using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;

/// <summary>
/// A hook in any language (DR 075 §8): a program run with the call's normalized JSON on stdin, in the
/// call's working directory and environment, under its budget. It answers on stdout
/// (<see cref="HookAnswer.Parse"/>) and exits 0. A start that fails, a nonzero exit, output that is no
/// answer, or a run past the budget makes it broken; past the budget it is killed with every process it
/// started before the call returns.
/// </summary>
public sealed class ProcessHook(string name, string folder, IReadOnlyList<string> run, HookDeclaration declaration) : IHook
{
    private const int StderrTail = 300;

    private static readonly TimeSpan KillGrace = TimeSpan.FromSeconds(2);
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false);

    private static Task? _abandoned;

    public string Name => name;

    public HookDeclaration Declaration => declaration;

    /// <summary>
    /// Whether a hook this process stopped left work behind it: a pipe a process outside its tree still
    /// holds open. The guard daemon retires rather than serve the next call beside it.
    /// </summary>
    public static bool LeftWorkRunning => Volatile.Read(ref _abandoned) is { IsCompleted: false };

    public HookAnswer? Answer(HookPayload payload)
    {
        using var process = Start();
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
        {
            var seconds = declaration.Budget.TotalSeconds.ToString(CultureInfo.InvariantCulture);
            throw new HookFailedException($"it ran past its {seconds} s budget, so it was stopped");
        }

        if (process.ExitCode != 0)
            throw new HookFailedException($"it exited {process.ExitCode.ToString(CultureInfo.InvariantCulture)}{Tail(stderr.Result)}");
        return HookAnswer.Parse(stdout.Result);
    }

    private Process Start()
    {
        var start = new ProcessStartInfo(Resolve(run[0]))
        {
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

    private static void Stop(Process process, Task work)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // It exited between the wait and the kill.
        }

        try
        {
            if (!work.Wait(KillGrace))
                Abandon(work);
        }
        catch (AggregateException)
        {
            // Killed: its pipes closed under the reads.
        }
    }

    private static void Abandon(Task work)
    {
        var earlier = Volatile.Read(ref _abandoned);
        Volatile.Write(ref _abandoned, earlier is { IsCompleted: false } ? Task.WhenAll(earlier, work) : work);
    }

    private static string Tail(string stderr)
    {
        var text = stderr.Trim();
        if (text.Length > StderrTail)
            text = "..." + text[^StderrTail..];
        return text.Length == 0 ? "" : ": " + text;
    }
}
