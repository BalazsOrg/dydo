namespace DynaDocs.Services.Merge;

using System.Text.Json.Nodes;

/// <summary>
/// Reads GitHub's JSON without trusting its shape: a missing member, or one of another kind, reads as
/// absent, so a malformed answer fails a check instead of throwing.
/// </summary>
internal static class GitHubJson
{
    public static JsonNode? At(JsonNode? node, params string[] path)
    {
        foreach (var name in path)
            node = node is JsonObject members ? members[name] : null;
        return node;
    }

    public static string? Text(JsonNode? node, params string[] path)
    {
        try
        {
            return At(node, path) is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
        }
        catch (InvalidOperationException)
        {
            // JSON can write half of a character, which is no text.
            return null;
        }
    }

    public static bool Flag(JsonNode? node, params string[] path) => YesNo(node, path) == true;

    /// <summary>True or false, or null when it is neither: a decision that must be there is not no because it is missing.</summary>
    public static bool? YesNo(JsonNode? node, params string[] path) =>
        At(node, path) is JsonValue value && value.TryGetValue<bool>(out var flag) ? flag : null;

    /// <summary>The list, or null when it is not there or a row of it is null: a list that must be there is not empty because it is missing.</summary>
    public static IReadOnlyList<JsonNode>? List(JsonNode? node, params string[] path) =>
        At(node, path) is JsonArray rows && rows.All(row => row != null) ? [.. rows.OfType<JsonNode>()] : null;

    public static IEnumerable<JsonNode> Items(JsonNode? node, params string[] path) =>
        At(node, path) is JsonArray items ? items.OfType<JsonNode>() : [];
}
