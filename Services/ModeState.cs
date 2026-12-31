namespace DynaDocs.Services;

using System.Text.Json;
using DynaDocs.Serialization;

internal sealed class ModeState(string? root = null)
{
    public static readonly IReadOnlyDictionary<string, string[]> Flags = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["overnight"] = ["off", "on"],
    };

    public string FilePath { get; } = ModeFilePath(root);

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
            throw new IOException(ex.Message, ex);
        }
        finally
        {
            DeleteQuietly(temporary);
        }
    }

    private static string ModeFilePath(string? root) => Path.Combine(
        root ?? Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "dydo"),
        "mode.json");

    private string ReadText()
    {
        var bytes = File.ReadAllBytes(FilePath);
        using var reader = new StreamReader(new MemoryStream(bytes));
        var text = reader.ReadToEnd();
        return bytes.AsSpan().EndsWith(reader.CurrentEncoding.GetBytes(text))
            ? text
            : throw new InvalidDataException("It holds bytes that are not text.");
    }

    // QUIRK(Unix): a rename needs no permission on the file it replaces, so a store the user may not write is refused by opening it.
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
        }
    }
}
