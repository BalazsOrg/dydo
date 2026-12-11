namespace DynaDocs.Services.Hooks;

using System.ComponentModel;
using System.Diagnostics;

/// <summary>
/// The hook processes running in this process (<see cref="ProcessHook"/>). The guard daemon stops them, each with every
/// process it started, when it gives up a call stuck past its budget and retires (DYD-2436); from then on a hook process
/// is stopped as it starts. A fresh guard process ends its hooks' waits by exiting, and never stops them here.
/// </summary>
public static class HookProcesses
{
    private static readonly HashSet<Process> Running = [];
    private static bool _stopped;

    /// <summary>Counts <paramref name="process"/> as running until the handle is disposed.</summary>
    internal static IDisposable Track(Process process)
    {
        lock (Running)
        {
            if (!_stopped)
            {
                Running.Add(process);
                return new Tracked(process);
            }
        }

        Stop(process);
        throw new HookFailedException("the guard daemon stopped its call's hooks as it retired");
    }

    /// <summary>Stops every hook process running, and each one that starts after.</summary>
    public static void StopAll()
    {
        Process[] running;
        lock (Running)
        {
            _stopped = true;
            running = [.. Running];
        }

        foreach (var process in running)
            Stop(process);
    }

    private static void Stop(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception or AggregateException)
        {
            // It exited already, or part of its tree could not be stopped.
        }
    }

    private sealed class Tracked(Process process) : IDisposable
    {
        public void Dispose()
        {
            lock (Running)
                Running.Remove(process);
        }
    }
}
