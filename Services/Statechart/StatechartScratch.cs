namespace DynaDocs.Services.Statechart;

using System.ComponentModel;
using Microsoft.Win32.SafeHandles;

internal sealed class StatechartScratch : IDisposable
{
    public string Path { get; }
    public string Journal { get; }
    private readonly string _identity;
    private SafeFileHandle? _registered;

    private StatechartScratch(string path, string journal, string identity)
    {
        Path = path;
        Journal = journal;
        _identity = identity;
    }

    // Without the temp the stage is never used, so the failed run takes its own stage back.
    public static (StatechartScratch Stage, StatechartScratch Temp) ReservePair(string parent, string temp, string state)
    {
        var stage = Reserve(parent, state, temporary: false);
        try { return (stage, Reserve(temp, state, temporary: true)); }
        catch
        {
            stage.DeleteUnused();
            throw;
        }
    }

    private static StatechartScratch Reserve(string parent, string state, bool temporary)
    {
        try { StatechartPaths.RequirePlainDirectory(parent); }
        catch (IOException) when (temporary && !OperatingSystem.IsWindows())
        {
            throw PosixStatechartFiles.UnusableTemp(parent,
                System.IO.Path.IsPathFullyQualified(parent) ? "there is a link in its path" : "it is not an absolute path");
        }
        StatechartPaths.RequirePlainDirectory(state);
        var nonce = Guid.NewGuid().ToString("N");
        var path = System.IO.Path.Combine(parent, ".statechart-" + nonce);
        var journal = System.IO.Path.Combine(state, "scratch-" + nonce + ".journal");
        using (var stream = new FileStream(journal, FileMode.CreateNew, FileAccess.Write))
        using (var writer = new StreamWriter(stream)) writer.WriteLine("reserving\n" + path);
        if (OperatingSystem.IsWindows()) WindowsStatechartFiles.CreateExclusive(path);
        else
        {
            try { PosixStatechartFiles.CreateExclusive(path); }
            catch (Win32Exception error)
            {
                throw temporary ? PosixStatechartFiles.UnusableTemp(parent, error.Message)
                    : new IOException($"Cannot write to {parent}: {error.Message}. Make that directory writable.", error);
            }
        }
        using var handle = Open(path);
        var identity = Identity(handle);
        File.AppendAllText(journal, "created-unregistered\n" + identity + "\n");
        return new StatechartScratch(path, journal, identity);
    }

    // Only the directory this run made, and only while empty: neither delete takes a directory that holds anything.
    private void DeleteUnused()
    {
        try
        {
            using var handle = Open(Path);
            if (Identity(handle) != _identity) throw new IOException("identity mismatch");
            if (OperatingSystem.IsWindows()) WindowsStatechartFiles.DeleteOnClose(handle);
            else Directory.Delete(Path, recursive: false);
            File.AppendAllText(Journal, "deleted-unused\n");
        }
        catch (Exception error) when (error is IOException or Win32Exception or UnauthorizedAccessException)
        {
            Retain("unused, but not deleted: " + error.Message);
        }
    }

    public void Register()
    {
        if (_registered is not null) throw new InvalidOperationException("Scratch is already registered.");
        var handle = Open(Path);
        try
        {
            if (Identity(handle) != _identity)
                throw new IOException("Statechart scratch was replaced before registration; retaining it.");
            File.AppendAllText(Journal, "registered\n");
            _registered = handle;
        }
        catch
        {
            handle.Dispose();
            throw;
        }
    }

    internal bool CleanupAfterDrain()
    {
        if (_registered is null)
        {
            Retain("unregistered: no deletion authority");
            return false;
        }
        if (Identity(_registered) != _identity)
        {
            Retain("identity mismatch");
            return false;
        }
        if (!OperatingSystem.IsWindows())
        {
            if (!PosixStatechartFiles.DeleteRegistered(Path, _registered))
            {
                Retain("directory path identity changed; foreign replacement retained");
                return false;
            }
        }
        else DeleteWindows();
        _registered.Dispose();
        _registered = null;
        File.AppendAllText(Journal, "deleted-after-authoritative-drain\n");
        return true;
    }

    private void DeleteWindows()
    {
        foreach (var entry in Directory.EnumerateFileSystemEntries(Path))
        {
            if ((File.GetAttributes(entry) & FileAttributes.Directory) != 0)
                Directory.Delete(entry, recursive: true);
            else File.Delete(entry);
        }
        WindowsStatechartFiles.DeleteOnClose(_registered!);
    }

    private static SafeFileHandle Open(string path) => OperatingSystem.IsWindows()
        ? WindowsStatechartFiles.Open(path) : PosixStatechartFiles.Open(path);

    private static string Identity(SafeFileHandle handle) => OperatingSystem.IsWindows()
        ? WindowsStatechartFiles.Identity(handle) : PosixStatechartFiles.Identity(handle);

    public void Retain(string reason) => File.AppendAllText(Journal, "retained: " + reason + "\n");
    public void Dispose() => _registered?.Dispose();
}
