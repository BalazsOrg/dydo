namespace DynaDocs.Tests;

using System.Diagnostics;

internal static class ProcessLiveness
{
    private const int Esrch = 3;

    internal static bool HasTerminated(int pid)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pid);
        if (OperatingSystem.IsLinux())
            return HasTerminatedOnLinux(pid, File.ReadAllText);
        try
        {
            using var process = Process.GetProcessById(pid);
            return process.HasExited;
        }
        catch (ArgumentException) { return true; }
    }

    internal static bool HasTerminatedOnLinux(int pid, Func<string, string> readStat)
    {
        _ = readStat("/proc/self/stat");
        var stat = ReadLinuxStat(pid, readStat);
        return stat is null || IsTerminatedLinuxState(pid, stat.Value.State);
    }

    internal static (string State, int Parent, ulong Start)? ReadLinuxStat(int pid, Func<string, string> readStat)
    {
        string stat;
        try
        {
            stat = readStat($"/proc/{pid}/stat");
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        catch (IOException e) when (e.HResult == Esrch) { return null; }

        var end = stat.LastIndexOf(')');
        if (!stat.StartsWith($"{pid} (", StringComparison.Ordinal) || end < 0)
            throw new InvalidDataException($"Invalid process stat for {pid}.");
        var fields = stat[(end + 1)..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length < 20 || !ulong.TryParse(fields[19], out var start) || !int.TryParse(fields[1], out var parent))
            throw new InvalidDataException($"Incomplete process stat for {pid}.");

        return (fields[0], parent, start);
    }

    internal static bool IsTerminatedLinuxState(int pid, string state)
    {
        return state switch
        {
            "Z" => true,
            "R" or "S" or "D" or "T" or "t" or "X" or "x" or "K" or "W" or "P" or "I" => false,
            _ => throw new InvalidDataException($"Unknown process state for {pid}: {state}.")
        };
    }

    internal static async Task WaitForTerminationAsync(int pid)
    {
        var elapsed = Stopwatch.StartNew();
        while (!HasTerminated(pid))
        {
            if (elapsed.Elapsed > TimeSpan.FromSeconds(5))
                throw new TimeoutException($"Process {pid} is still running.");
            await Task.Delay(20);
        }
    }
}
