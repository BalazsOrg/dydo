namespace DynaDocs.Models;

using System.Text.Json.Serialization;

public sealed record GuardLiftEntry
{
    [JsonPropertyName("lifted")]
    public DateTime Lifted { get; init; }

    [JsonPropertyName("expires")]
    public DateTime Expires { get; init; }

    [JsonPropertyName("path")]
    public string? Path { get; init; }

    [JsonPropertyName("whole")]
    public bool Whole { get; init; }

    [JsonPropertyName("cwd")]
    public string? Cwd { get; init; }

    public bool HoldsAt(DateTimeOffset now) =>
        now.UtcDateTime >= Lifted.ToUniversalTime() && now.UtcDateTime < Expires.ToUniversalTime();
}
