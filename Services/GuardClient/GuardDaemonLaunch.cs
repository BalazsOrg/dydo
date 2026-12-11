namespace DynaDocs.Services.GuardClient;

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

/// <summary>
/// A daemon the client started, detached from the client's host: its standard streams are pipes of the client's own,
/// which the client drains while it lives, so a host waiting for the hook's output to close never waits on the daemon
/// (Claude Code's hooks reference, "Hooks that start a background process"). It runs in the temp folder, never in the
/// call's directory, which a worktree removal may delete, and on Windows it gets no console window.
/// </summary>
public sealed class GuardDaemonLaunch
{
    private const int KeptOutput = 2048;

    private const int StdInputHandle = -10;
    private const int StdOutputHandle = -11;
    private const int StdErrorHandle = -12;
    private const uint HandleFlagInherit = 1;
    private static readonly int[] StandardHandles = [StdInputHandle, StdOutputHandle, StdErrorHandle];

    private readonly StringBuilder _output = new();

    private GuardDaemonLaunch(Process process)
    {
        Process = process;
        process.OutputDataReceived += (_, line) => Keep(line.Data);
        process.ErrorDataReceived += (_, line) => Keep(line.Data);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        process.StandardInput.Close();
    }

    public Process Process { get; }

    /// <summary>Starts <paramref name="program"/> with <paramref name="arguments"/>, which run <c>dydo guard daemon</c>.</summary>
    public static GuardDaemonLaunch Start(string program, IReadOnlyList<string> arguments)
    {
        var start = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetTempPath(),
        };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        var process = OperatingSystem.IsWindows() ? StartKeepingTheHostsPipes(start) : Process.Start(start);
        return new GuardDaemonLaunch(process ?? throw new IOException($"{program} did not start."));
    }

    /// <summary>Once the daemon has exited: its exit code and the first line it printed that is no stack frame.</summary>
    public string ExitNote()
    {
        Process.WaitForExit();
        string printed;
        lock (_output)
            printed = _output.ToString();
        var said = printed.Split('\n').Select(line => line.Trim()).FirstOrDefault(line => line.Length > 0 && !line.StartsWith("at ", StringComparison.Ordinal));
        return said == null ? $"code {Process.ExitCode}" : $"code {Process.ExitCode}: {said}";
    }

    private void Keep(string? line)
    {
        if (line == null)
            return;
        lock (_output)
        {
            if (_output.Length < KeptOutput)
                _output.Append(line).Append('\n');
        }
    }

    // CreateProcess hands a child every inheritable handle of its parent once any stream is redirected, and the
    // client's own standard handles are the host's pipes. A daemon holding them would keep the host waiting for the
    // hook's output to close, so they are not inheritable while the daemon starts.
    private static Process? StartKeepingTheHostsPipes(ProcessStartInfo start)
    {
        var handles = StandardHandles.Select(GetStdHandle).Where(handle => handle != 0 && handle != -1).Distinct().ToList();
        var flags = handles.Select(handle => GetHandleInformation(handle, out var flag) != 0 ? flag : 0).ToList();
        foreach (var handle in handles)
            SetHandleInformation(handle, HandleFlagInherit, 0);
        try
        {
            return Process.Start(start);
        }
        finally
        {
            for (var i = 0; i < handles.Count; i++)
                SetHandleInformation(handles[i], HandleFlagInherit, flags[i] & HandleFlagInherit);
        }
    }

    [DllImport("kernel32.dll")]
    private static extern nint GetStdHandle(int standardHandle);

    [DllImport("kernel32.dll")]
    private static extern int GetHandleInformation(nint handle, out uint flags);

    [DllImport("kernel32.dll")]
    private static extern int SetHandleInformation(nint handle, uint mask, uint flags);
}
