namespace DynaDocs.Models;

using System.Text.Json.Serialization;

/// <summary>
/// One line of the guard lift record (DR 075 §9): when the user lifted, until when (both UTC), the
/// path it opens in the protected tier's normalised form, or <see cref="Whole"/> for the whole tier,
/// and the directory the user ran it from.
/// </summary>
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

    /// <summary>
    /// Whether the lift holds at <paramref name="now"/>: from when the user made it until it expires
    /// on its own.
    /// </summary>
    public bool HoldsAt(DateTimeOffset now) =>
        now.UtcDateTime >= Lifted.ToUniversalTime() && now.UtcDateTime < Expires.ToUniversalTime();
}
