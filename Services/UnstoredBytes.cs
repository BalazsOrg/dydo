namespace DynaDocs.Services;

using System.Security.Cryptography;
using System.Text;

internal sealed record UnstoredBytes(string Name, bool Lfs)
{
    private const string LfsPointer = "version https://git-lfs.github.com/spec/";

    public static IEnumerable<UnstoredBytes> In(string folder, Func<string[], GitResult> git, string? innerLfsStorage = null)
    {
        var listed = git(["ls-files", "--stage", "-z"]);
        if (!listed.Ok)
            throw new InvalidDataException($"git could not list its files: {listed.ErrorLine}");
        foreach (var entry in listed.Entries.Where(entry => entry.StartsWith("100", StringComparison.Ordinal)).Select(entry => entry.Split('\t', 2)))
            if (Holds(folder, entry[1], entry[0].Split(' ')[1], git, innerLfsStorage, out var lfs))
                yield return new UnstoredBytes(entry[1], lfs);
    }

    // QUIRK(Git): it calls a file unchanged even when its clean filter left a part out, so only the bytes decide.
    private static bool Holds(string folder, string path, string blob, Func<string[], GitResult> git, string? innerLfsStorage, out bool lfs)
    {
        lfs = false;
        var file = new FileInfo(LinkSafeDelete.Extended(Path.Combine(folder, path)));
        if (!file.Exists || LinkSafeDelete.IsLink(file) || IsBlob(file, blob, unixLines: false) || IsBlob(file, blob, unixLines: true) || ArchivePlan.LinkOnPath(folder, path) != null)
            return false;
        if (git(["check-attr", "-z", "filter", "--", path]) is { Ok: true } attribute && attribute.Entries is [_, _, "unspecified" or "unset"])
            return git(["hash-object", "--path=" + path, "--", path]).Text.Trim() != blob;
        // QUIRK(Git LFS): cat-file --filters can make it download the file, so the hash in its pointer is compared instead.
        if (git(["cat-file", "blob", blob]) is { Ok: true } stored && stored.Text.StartsWith(LfsPointer, StringComparison.Ordinal))
        {
            lfs = true;
            var oid = SafeDeletePaths.Hash(file.FullName).ToLowerInvariant();
            if (!stored.Text.Contains("oid sha256:" + oid, StringComparison.Ordinal))
                return true;
            if (innerLfsStorage == null)
                return false;
            var copy = Path.Combine(innerLfsStorage, "objects", oid[..2], oid[2..4], oid);
            return !File.Exists(copy) || !SafeDeletePaths.Hash(copy).Equals(oid, StringComparison.OrdinalIgnoreCase);
        }
        var written = git(["cat-file", "--filters", "--path=" + path, blob]);
        if (!written.Ok)
            return true;
        using var here = file.OpenRead();
        using var again = new MemoryStream(written.Output);
        return Digest(here, HashAlgorithmName.SHA256, "") != Digest(again, HashAlgorithmName.SHA256, "");
    }

    private static bool IsBlob(FileInfo file, string blob, bool unixLines)
    {
        var length = file.Length;
        if (unixLines)
        {
            using var counted = file.OpenRead();
            length = 0;
            Read(counted, unixLines, part => length += part.Length);
            if (length == file.Length)
                return false;
        }

        using var content = file.OpenRead();
        return Digest(content, blob.Length == 64 ? HashAlgorithmName.SHA256 : HashAlgorithmName.SHA1, $"blob {length}\0", unixLines) == blob;
    }

    private static string Digest(Stream content, HashAlgorithmName algorithm, string header, bool unixLines = true)
    {
        using var hash = IncrementalHash.CreateHash(algorithm);
        hash.AppendData(Encoding.ASCII.GetBytes(header));
        Read(content, unixLines, part => hash.AppendData(part));
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private delegate void Part(ReadOnlySpan<byte> bytes);

    private static void Read(Stream content, bool unixLines, Part take)
    {
        var buffer = new byte[128 * 1024];
        var held = false;
        for (int read; (read = content.Read(buffer)) > 0;)
        {
            var rest = buffer.AsSpan(0, read);
            if (held && rest[0] != '\n')
                take("\r"u8);
            held = unixLines && rest[^1] == '\r';
            if (held)
                rest = rest[..^1];
            for (var end = 0; unixLines && (end = rest.IndexOf("\r\n"u8)) >= 0; rest = rest[(end + 1)..])
                take(rest[..end]);
            take(rest);
        }

        if (held)
            take("\r"u8);
    }
}
