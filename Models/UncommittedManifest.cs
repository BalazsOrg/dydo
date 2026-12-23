namespace DynaDocs.Models;

/// <summary>
/// The <c>manifest.json</c> of an uncommitted-work archive entry. Entries the former <c>dydo clean</c>
/// wrote have the same fields without the hashes and trees, which are then null.
/// </summary>
internal sealed class UncommittedManifest
{
    public string? Worktree { get; set; }
    public string? Branch { get; set; }
    public string? Head { get; set; }
    public DateTime ArchivedUtc { get; set; }
    public string? WorkingTree { get; set; }
    public string? StagedTree { get; set; }
    public List<UncommittedFile>? Files { get; set; }
    public List<UncommittedLink>? Links { get; set; }
}
