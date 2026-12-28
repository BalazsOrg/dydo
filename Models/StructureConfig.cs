namespace DynaDocs.Models;

using System.Text.Json.Serialization;

public class StructureConfig
{
    private string _root = "dydo";

    [JsonPropertyName("root")]
    public string Root
    {
        get => _root;
        set => (_root, NamesRoot) = (value, value is { Length: > 0 });
    }

    /// <summary>Whether the file names a root itself, so <see cref="Root"/> is not the default.</summary>
    [JsonIgnore]
    public bool NamesRoot { get; private set; }
}
