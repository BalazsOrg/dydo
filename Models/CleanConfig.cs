namespace DynaDocs.Models;

using System.Text.Json.Serialization;

public class CleanConfig
{
    public const int DefaultArchiveSizeCapMb = 1024;

    /// <summary>The size cap, in megabytes, of the archive's uncommitted-work entries: a worktree whose work would pass it stays, and no entry goes for its size.</summary>
    [JsonPropertyName("archiveSizeCapMb")]
    public int? ArchiveSizeCapMb { get; set; }
}
