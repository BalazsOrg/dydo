namespace DynaDocs.Services.Merge;

using System.Text.Json.Nodes;

internal static class GitHubJson
{
    public static JsonNode? At(JsonNode? node, params string[] path)
    {
        foreach (var name in path)
            node = node is JsonObject members ? members[name] : null;
        return node;
    }

    public static string? Text(JsonNode? node, params string[] path) =>
        At(node, path) is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    public static bool Flag(JsonNode? node, params string[] path) => YesNo(node, path) == true;

    public static bool? YesNo(JsonNode? node, params string[] path) =>
        At(node, path) is JsonValue value && value.TryGetValue<bool>(out var flag) ? flag : null;

    public static IReadOnlyList<JsonNode>? List(JsonNode? node, params string[] path) =>
        At(node, path) is JsonArray rows && rows.All(row => row != null) ? [.. rows.OfType<JsonNode>()] : null;

    public static IEnumerable<JsonNode> Items(JsonNode? node, params string[] path) =>
        At(node, path) is JsonArray items ? items.OfType<JsonNode>() : [];
}
