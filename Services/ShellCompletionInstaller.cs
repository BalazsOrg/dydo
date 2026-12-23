namespace DynaDocs.Services;

using System.Diagnostics;
using System.Text;

public static class ShellCompletionInstaller
{
    private const string Marker = "# dydo shell completions";
    private static readonly TimeSpan LockWait = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// Returns a status message on success, or null if skipped/failed.
    /// </summary>
    public static string? Install()
    {
        try
        {
            var (shell, profilePath) = DetectShell();
            if (shell == null || profilePath == null)
                return null;

            return InstallToProfile(shell, profilePath);
        }
        catch
        {
            // Best-effort: never fail init
            return null;
        }
    }

    /// <summary>
    /// Adds the completion block to a profile that lacks it. The marker check and the write share one
    /// exclusive handle on the profile, so installs running at once add one block between them. A
    /// profile that stays locked, or that cannot be locked, throws and is left untouched.
    /// </summary>
    public static string? InstallToProfile(string shell, string profilePath)
    {
        var sourcingLine = shell switch
        {
            "bash" => "eval \"$(dydo completions bash)\"",
            "zsh" => "eval \"$(dydo completions zsh)\"",
            "powershell" => "dydo completions powershell | Out-String | Invoke-Expression",
            _ => null
        };

        if (sourcingLine == null)
            return null;

        var block = $"\n{Marker}\n{sourcingLine}\n";
        using var profile = OpenOrCreate(profilePath, block);
        var installed = profile == null || Extend(profile, shell, block);

        return installed ? $"Shell completions installed ({shell} → {Path.GetFileName(profilePath)})" : null;
    }

    private static bool Extend(FileStream profile, string shell, string block)
    {
        var bytes = new byte[profile.Length];
        profile.ReadExactly(bytes);
        var encoding = EncodingOf(bytes);
        return shell == "powershell" && RepairLegacyLines(profile, bytes, encoding)
            || AppendBlock(profile, bytes, block, encoding);
    }

    // The profile as an exclusive handle, or null when there was none and this call wrote it.
    private static FileStream? OpenOrCreate(string profilePath, string block)
    {
        var waited = Stopwatch.StartNew();
        while (true)
        {
            try
            {
                if (File.Exists(profilePath))
                    return OpenLocked(profilePath);
                CreateWith(profilePath, block);
                return null;
            }
            catch (IOException) when (waited.Elapsed < LockWait)
            {
                Thread.Sleep(10); // another install holds the profile, or has just created it
            }
        }
    }

    // An exclusive create needs no lock and overwrites nothing that appears meanwhile. A write that fails takes the
    // new file with it: an empty profile would, for bash, hide ~/.profile.
    private static void CreateWith(string profilePath, string block)
    {
        EnsureProfileDirectory(profilePath);
        using var profile = new FileStream(profilePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 0);
        try
        {
            profile.Write(Encoding.UTF8.GetBytes(block));
        }
        catch
        {
            File.Delete(profilePath);
            throw;
        }
    }

    // The profile is its own lock, so every path that leads to it, links included, meets the same one.
    // A named mutex would not do: in the native build it reaches no other process.
    private static FileStream OpenLocked(string profilePath)
    {
        var profile = new FileStream(profilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        try
        {
            RequireLock(profilePath);
            return profile;
        }
        catch
        {
            profile.Dispose();
            throw;
        }
    }

    // Some file systems, and a .NET switch, let every open succeed. Only a second open refused because the file is in
    // use shows that the first one holds; any other failure shows nothing, and the profile is left alone.
    private static void RequireLock(string profilePath)
    {
        try
        {
            using (new FileStream(profilePath, FileMode.Open, FileAccess.Read, FileShare.None))
                throw new NotSupportedException($"File locks do not work on {profilePath}.");
        }
        catch (IOException error) when (InUse(error))
        {
        }
    }

    // EWOULDBLOCK on Linux and on macOS, ERROR_SHARING_VIOLATION on Windows.
    private static bool InUse(IOException error) => error.HResult is 11 or 35 or unchecked((int)0x80070020);

    private static Encoding EncodingOf(byte[] bytes)
    {
        using var reader = new StreamReader(new MemoryStream(bytes), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        reader.Peek();
        return reader.CurrentEncoding;
    }

    private static bool AppendBlock(FileStream profile, byte[] bytes, string block, Encoding encoding)
    {
        if (bytes.AsSpan().IndexOf(encoding.GetBytes(Marker)) >= 0)
            return false;

        profile.Seek(0, SeekOrigin.End); // the end as it is now: a program that ignores the lock may have added text
        profile.Write(encoding.GetBytes(block));
        return true;
    }

    private static bool RepairLegacyLines(FileStream profile, byte[] bytes, Encoding encoding)
    {
        var offsets = LegacyInsertionOffsets(bytes, encoding);
        if (offsets.Count == 0)
            return false;

        // Splice bytes instead of rewriting text: unrelated profile bytes may not decode cleanly.
        using var migrated = new MemoryStream();
        var start = 0;
        foreach (var offset in offsets.Order())
        {
            migrated.Write(bytes.AsSpan(start, offset - start));
            migrated.Write(encoding.GetBytes(" | Out-String"));
            start = offset;
        }
        migrated.Write(bytes.AsSpan(start));
        profile.Position = 0;
        profile.Write(migrated.ToArray());
        return true;
    }

    private static List<int> LegacyInsertionOffsets(byte[] bytes, Encoding encoding)
    {
        var offsets = new List<int>();
        var newline = encoding.GetBytes("\n");
        var crlf = encoding.GetBytes("\r\n");
        var preamble = encoding.GetPreamble();
        var contentStart = bytes.AsSpan().StartsWith(preamble) ? preamble.Length : 0;
        foreach (var ending in new[] { "\n", "\r\n" })
        {
            var prefix = encoding.GetBytes($"{Marker}{ending}dydo completions powershell");
            var legacy = encoding.GetBytes($"{Marker}{ending}dydo completions powershell | Invoke-Expression");
            var cursor = contentStart;
            while (cursor <= bytes.Length - legacy.Length)
            {
                var relative = bytes.AsSpan(cursor).IndexOf(legacy);
                if (relative < 0) break;
                var index = cursor + relative;
                var startsLine = index == contentStart || bytes.AsSpan(0, index).EndsWith(newline);
                var remainder = bytes.AsSpan(index + legacy.Length);
                var endsLine = remainder.IsEmpty || remainder.StartsWith(newline) || remainder.StartsWith(crlf);
                if (startsLine && endsLine && (index - contentStart) % newline.Length == 0)
                    offsets.Add(index + prefix.Length);
                cursor = index + legacy.Length;
            }
        }
        return offsets;
    }

    private static void EnsureProfileDirectory(string profilePath)
    {
        var dir = Path.GetDirectoryName(profilePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
    }

    public static (string? Shell, string? ProfilePath) DetectShell() => SelectProfile(
        Environment.GetEnvironmentVariable("SHELL"), OperatingSystem.IsWindows(), Environment.GetFolderPath, File.Exists);

    /// <summary>
    /// The profile the user's shell reads, or nulls when no known shell is named or the folder that
    /// holds its profile is missing or not a full path: a path built on that would land in the working
    /// directory (DYD-3049).
    /// </summary>
    internal static (string? Shell, string? ProfilePath) SelectProfile(
        string? shell, bool windows, Func<Environment.SpecialFolder, string> folder, Func<string, bool> exists)
    {
        // $SHELL decides on every platform, so Git Bash on Windows gets its own profile.
        if (Names(shell, "zsh"))
            return Under(Environment.SpecialFolder.UserProfile, "zsh", home => Path.Combine(home, ".zshrc"));

        if (Names(shell, "bash"))
            return Under(Environment.SpecialFolder.UserProfile, "bash", home =>
                exists(Path.Combine(home, ".bashrc")) ? Path.Combine(home, ".bashrc") : Path.Combine(home, ".bash_profile"));

        if (string.IsNullOrEmpty(shell) && windows)
            return Under(Environment.SpecialFolder.MyDocuments, "powershell",
                documents => Path.Combine(documents, "PowerShell", "Microsoft.PowerShell_profile.ps1"));

        return (null, null);

        (string?, string?) Under(Environment.SpecialFolder root, string name, Func<string, string> profile)
        {
            var directory = folder(root);
            return Path.IsPathFullyQualified(directory) ? (name, profile(directory)) : (null, null);
        }
    }

    private static bool Names(string? shell, string name) =>
        shell != null && (shell.EndsWith("/" + name) || shell.EndsWith("\\" + name));
}
