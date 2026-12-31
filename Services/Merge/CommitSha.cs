namespace DynaDocs.Services.Merge;

internal static class CommitSha
{
    public static string Short(string sha) => sha.Length > 12 ? sha[..12] : sha;
}
