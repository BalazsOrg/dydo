namespace DynaDocs.Services;

internal sealed class SafeDeleteGitHubTarget(string url, string branch, string? oid)
{
    internal string Url { get; } = url;
    internal string Branch { get; } = branch;
    internal string? Oid { get; } = oid;
    internal (string Id, string Visibility, bool Fork, int Forks)? Metadata { get; set; }
    internal bool DeletedByInvocation { get; set; }
}
