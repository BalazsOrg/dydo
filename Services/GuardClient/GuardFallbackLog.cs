namespace DynaDocs.Services.GuardClient;

using System.Text;

/// <summary>
/// The user's log of guard fallbacks, one JSON line each (<see cref="GuardFallbackEntry"/>), in the daemon endpoint's
/// directory: every process of the user finds it there whatever its environment, and only the user can read it. Under
/// /tmp on Linux and macOS, so a reboot clears it. Each writer holds the file alone while it appends its line.
/// </summary>
public sealed class GuardFallbackLog(GuardDaemonEndpoint endpoint)
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(1);

    public string Path => System.IO.Path.Combine(endpoint.Directory, "fallbacks.log");

    /// <summary>Appends <paramref name="entry"/>; returns null once it is written, or why it could not be.</summary>
    public string? TryAppend(GuardFallbackEntry entry)
    {
        try
        {
            endpoint.PrepareDirectory();
            using var file = Open(FileMode.Append, FileAccess.Write, FileShare.None);
            file.Write(Encoding.UTF8.GetBytes(entry.ToJsonLine() + "\n"));
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ex.Message;
        }
    }

    /// <summary>Every entry the log holds, oldest first; a line that holds none is skipped.</summary>
    public IReadOnlyList<GuardFallbackEntry> Read()
    {
        if (!File.Exists(Path))
            return [];
        using var file = Open(FileMode.Open, FileAccess.Read, FileShare.Read);
        using var reader = new StreamReader(file, Encoding.UTF8);
        return reader.ReadToEnd().Split('\n').Select(GuardFallbackEntry.Parse).OfType<GuardFallbackEntry>().ToList();
    }

    // Another process appending holds the file a moment; on Unix the share mode is an advisory lock.
    private FileStream Open(FileMode mode, FileAccess access, FileShare share)
    {
        var giveUp = Environment.TickCount64 + (long)Patience.TotalMilliseconds;
        while (true)
        {
            try
            {
                return new FileStream(Path, mode, access, share);
            }
            catch (IOException) when (Environment.TickCount64 < giveUp && File.Exists(Path))
            {
                Thread.Sleep(10);
            }
        }
    }
}
