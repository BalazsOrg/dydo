namespace DynaDocs.Models;

using System.Text.Json.Serialization;

/// <summary>The file token limit of DR 069: a number an adopting project may change, and its ignore file.</summary>
public class TokenLimitConfig
{
    public const int DefaultTokens = 5000;
    public const string DefaultIgnoreFile = "token-limit.ignore";

    /// <summary>The most tokens, counted as bytes ÷ 4, a file a change adds or changes may hold.</summary>
    [JsonPropertyName("tokens")]
    public int? Tokens { get; set; }

    /// <summary>The ignore file's path from the project root.</summary>
    [JsonPropertyName("ignoreFile")]
    public string? IgnoreFile { get; set; }
}
