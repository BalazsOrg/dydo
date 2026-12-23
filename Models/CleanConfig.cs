namespace DynaDocs.Models;

using System.Text.Json.Serialization;

public class CleanConfig
{
    public const int DefaultArchiveSizeCapMb = 1024;

    /// <summary>The size cap, in megabytes, of the archive's uncommitted-work entries; past it the oldest are pruned.</summary>
    [JsonPropertyName("archiveSizeCapMb")]
    public int? ArchiveSizeCapMb { get; set; }
}
