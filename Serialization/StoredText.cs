namespace DynaDocs.Serialization;

using System.Text;

/// <summary>
/// A file's text exactly as stored, a BOM kept as U+FEFF, and the encoding its bytes were in, so a
/// rewrite goes back in that encoding (<see cref="JsonText.Encode"/>). <paramref name="Exact"/> is
/// false when the file holds bytes that encoding cannot: they read as U+FFFD, so writing the text
/// back would lose them.
/// </summary>
internal sealed record StoredText(string Text, Encoding Encoding, bool Exact)
{
    private static readonly Encoding Utf8 = new UTF8Encoding(false);

    // Detected by BOM, as File.ReadAllText does; UTF-32LE first, since its BOM begins with UTF-16LE's.
    private static readonly Encoding[] BomEncodings =
    [
        new UTF32Encoding(bigEndian: false, byteOrderMark: true),
        new UTF32Encoding(bigEndian: true, byteOrderMark: true),
        new UTF8Encoding(true),
        new UnicodeEncoding(bigEndian: false, byteOrderMark: true),
        new UnicodeEncoding(bigEndian: true, byteOrderMark: true),
    ];

    /// <summary>The file in the encoding its BOM names, UTF-8 without one; null when absent.</summary>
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
