namespace DynaDocs.Services;

using System.Text.Json;
using DynaDocs.Serialization;

/// <summary>
/// The machine mode behind <c>dydo mode</c>: one flag-to-value map per user and machine, kept beside
/// the saved-map cache under local application data (DR 052) so every project and every agent on
/// this machine reads the same value. A store nobody has written yet reads as the defaults; one that
/// is there but cannot be read has no known value, and the next set replaces it.
/// </summary>
internal sealed class ModeState(string? root = null)
{
    /// <summary>Every flag with its allowed values; the first value is the default.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Flags = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["overnight"] = ["off", "on"],
    };

    /// <summary>
    /// The full path of the mode store file. Without DoNotVerify a missing local application data
    /// folder comes back empty, and the store would land in the working directory (DYD-3360).
    /// </summary>
    public string FilePath { get; } = Path.Combine(
        root ?? Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "dydo"),
        "mode.json");

    /// <summary>Every flag with its current value, or the defaults while no store exists.</summary>
    /// <exception cref="IOException">The store is there, but holds no valid value for every flag or cannot be read.</exception>
    public IReadOnlyList<KeyValuePair<string, string>> Read()
    {
        try
        {
            var stored = JsonSerializer.Deserialize(ReadText(), DydoDefaultJsonContext.Default.DictionaryStringString) ?? [];
            return Flags.Select(flag => stored.TryGetValue(flag.Key, out var value) && flag.Value.Contains(value)
                ? KeyValuePair.Create(flag.Key, value)
                : throw new InvalidDataException($"It holds no valid value for {flag.Key}.")).ToList();
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException && NothingInItsPlace())
        {
            return Flags.Select(flag => KeyValuePair.Create(flag.Key, flag.Value[0])).ToList();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            throw new IOException(ex.Message, ex);
        }
    }

    /// <summary>
    /// Stores a value the caller has checked against <see cref="Flags"/>. The new store is written beside
    /// the old one and then renamed over it, so a set that fails leaves the previous value in place.
    /// </summary>
    public void Set(string flag, string value)
    {
        var values = Flags.ToDictionary(known => known.Key, known => known.Value[0], StringComparer.Ordinal);
        try
        {
            foreach (var (known, current) in Read())
                values[known] = current;
        }
        catch (IOException)
        {
            // Nothing readable to carry over: this set replaces the store.
        }
        values[flag] = value;

        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var target = WritableTarget();
        var temporary = $"{target}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 0))
            {
                stream.Write(JsonSerializer.SerializeToUtf8Bytes(values, DydoDefaultJsonContext.Default.DictionaryStringString));
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, target, overwrite: true);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            throw new IOException(ex.Message, ex); // how .NET reports a write past the file-size limit
        }
        finally
        {
            DeleteQuietly(temporary);
        }
    }

    // Decoding quietly replaces bytes that are not text, so only a faithful one gives the same bytes back.
    private string ReadText()
    {
        var bytes = File.ReadAllBytes(FilePath);
        using var reader = new StreamReader(new MemoryStream(bytes)); // UTF-8, unless a byte order mark says otherwise
        var text = reader.ReadToEnd();
        return bytes.AsSpan().EndsWith(reader.CurrentEncoding.GetBytes(text))
            ? text
            : throw new InvalidDataException("It holds bytes that are not text.");
    }

    // A rename needs no permission on the file it replaces, so a store the user may not write is refused
    // here, by opening it. A linked store stays a link: the file it points at is the one replaced.
    private string WritableTarget()
    {
        try
        {
            using (new FileStream(FilePath, FileMode.Open, FileAccess.Write))
                return File.ResolveLinkTarget(FilePath, returnFinalTarget: true)?.FullName ?? FilePath;
        }
        catch (FileNotFoundException)
        {
            return FilePath;
        }
    }

    // Not found also covers a store that links to a missing file and a file where its folder belongs.
    private bool NothingInItsPlace() =>
        new FileInfo(FilePath).LinkTarget == null && !File.Exists(Path.GetDirectoryName(FilePath));

    private static void DeleteQuietly(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover temporary file is harmless; the set's own outcome is what the user needs to see.
        }
    }
}
