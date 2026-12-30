namespace DynaDocs.Commands;

using System.Security.Cryptography;
using System.Text;

internal static class ReleasedEntryPoints
{
    private static readonly HashSet<string> BodyHashes =
    [
        "99a04b3b17d244a40b81ae37fc2e47f1a944a416c35f22e53f38d19f6574a0ad",
        "f09d631af5bec0300254ee7e6c75d29200d7e5e6dcbdf9efb704dcd4ae243fd3",
        "6f66bac16fd49884d8a623a4771180aa0c9f5a14f2e6b4f5fcb084cad5fc0d3d",
        "f141627e38aa83a4a8636ec0eaafc6e8ff094a84860fd4c4aedc460725920394",
        "b17458d76c7f689fbd81d47076df48d6ebd0bb4fcd89e7b8a76b341ced7c34f8",
        "a233eecbc3703fa7259dd49a43940c2adf50e110eaa1f8247cf28abaf3f9be9b",
    ];

    public static bool Generated(string normalized)
    {
        var newline = normalized.IndexOf('\n');
        if (newline < 0 || !normalized.StartsWith("# ", StringComparison.Ordinal))
            return false;

        var body = normalized[(newline + 1)..];
        return BodyHashes.Contains(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body))));
    }
}
