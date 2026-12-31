namespace DynaDocs.Serialization;

using System.Text;

internal sealed record StoredText(string Text, Encoding Encoding, bool Exact)
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false);

    // QUIRK(Unicode): the UTF-32LE mark begins with the UTF-16LE one, so it is asked for first.
    private static readonly Encoding[] BomEncodings =
    [
        new UTF32Encoding(bigEndian: false, byteOrderMark: true),
        new UTF32Encoding(bigEndian: true, byteOrderMark: true),
        new UTF8Encoding(true),
        new UnicodeEncoding(bigEndian: false, byteOrderMark: true),
        new UnicodeEncoding(bigEndian: true, byteOrderMark: true),
    ];

    public static StoredText? Read(string path)
    {
        if (!File.Exists(path))
            return null;
        var bytes = File.ReadAllBytes(path);
        var encoding = BomEncodings.FirstOrDefault(candidate => bytes.AsSpan().StartsWith(candidate.Preamble)) ?? Utf8;
        var text = encoding.GetString(bytes);
        return new StoredText(text, encoding, encoding.GetBytes(text).AsSpan().SequenceEqual(bytes));
    }

    internal static void Replace(string path, StoredText? previous, string text)
    {
        var temp = path + "." + Guid.NewGuid() + ".tmp";
        try
        {
            File.WriteAllText(temp, text, previous?.Encoding ?? Utf8);
            if (Read(path) != previous)
                throw new IOException($"{path} changed during repair.");
            File.Move(temp, path, overwrite: previous != null);
        }
        finally { File.Delete(temp); }
    }
}
