namespace DynaDocs.Services.Merge;

using System.Text.Json.Nodes;

internal sealed record GitHubReply(int Status, JsonNode? Json, string Error)
{
    public string Message => GitHubJson.Text(Json, "message") is { Length: > 0 } message ? message : Error;

    public string Reason => (Status, Message) switch
    {
        (0, _) => Error,
        (_, "") => $"HTTP {Status}",
        _ => $"{Message} (HTTP {Status})"
    };
}
