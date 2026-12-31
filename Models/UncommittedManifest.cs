namespace DynaDocs.Models;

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

    public List<string>? Commits { get; set; }
}
