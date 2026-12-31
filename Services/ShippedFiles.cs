namespace DynaDocs.Services;

using System.Security.Cryptography;

internal static class ShippedFiles
{
    private const string Listing = "shipped-files.txt";

    private static readonly Lazy<Dictionary<string, string>> Hashes = new(ReadHashes);

    public static bool HoldsUnchanged(string projectRoot, string relative) =>
        Hashes.Value.TryGetValue(relative, out var shipped)
        && !IsDydosOwnRepository(projectRoot)
        && MatchesShipped(File.ReadAllBytes(Path.Combine(projectRoot, relative)), shipped);

    private static Dictionary<string, string> ReadHashes() => ScaffoldTree.Read(Listing)
        .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(line => line.Split(' ', 2))
        .ToDictionary(row => row[1].Replace('\\', '/'), row => row[0], StringComparer.Ordinal);

    private static bool IsDydosOwnRepository(string projectRoot) => File.Exists(Path.Combine(projectRoot, "DynaDocs.csproj"));

    private static bool MatchesShipped(byte[] content, string shipped) =>
        Hash(content) == shipped || Hash(WithLineFeeds(content)) == shipped;

    private static string Hash(byte[] content) => Convert.ToHexString(SHA256.HashData(content));

    private static byte[] WithLineFeeds(byte[] content) =>
        [.. content.Where((value, index) => value != '\r' || index + 1 == content.Length || content[index + 1] != '\n')];
}
