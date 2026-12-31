namespace DynaDocs.Models;

using System.Text.Json.Serialization;

public class NudgeConfig
{
    private string _audience = "all";

    [JsonPropertyName("pattern")]
    public string Pattern { get; set; } = "";

    [JsonPropertyName("message")]
    public string Message { get; set; } = "";

    [JsonPropertyName("severity")]
    public string Severity { get; set; } = "block";

    [JsonPropertyName("match")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Match { get; set; }

    /// <summary>
    /// For a shipped nudge, the text a command must hold before <see cref="Pattern"/> can match it
    /// (<see cref="Services.RequiredText"/>); empty when the pattern must always run.
    /// </summary>
    [JsonIgnore]
    public string[][]? Required { get; init; }

    [JsonIgnore]
    public bool IsCommandMatch => Match == null || string.Equals(Match, "command", StringComparison.OrdinalIgnoreCase);

    [JsonIgnore]
    public bool IsNewFileMatch => string.Equals(Match, "new-file", StringComparison.OrdinalIgnoreCase);

    [JsonIgnore]
    public string Audience
    {
        get => _audience;
        set => _audience = value.ToLowerInvariant();
    }

    [JsonIgnore]
    public bool HasAudience { get; private set; }

    [JsonPropertyName("audience")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? SerializedAudience
    {
        get => _audience == "all" ? null : _audience;
        set
        {
            HasAudience = true;
            _audience = value?.ToLowerInvariant() ?? "";
        }
    }
}
