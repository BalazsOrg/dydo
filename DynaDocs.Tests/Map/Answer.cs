namespace DynaDocs.Tests.Map;

using System.Net;
using System.Text.Json;

/// <summary>One answer the map server gave the page.</summary>
internal sealed record Answer(HttpStatusCode Status, string? MediaType, string Body)
{
    public JsonElement Json => JsonDocument.Parse(Body).RootElement;

    /// <summary>The error envelope's code, or null when the answer is no error.</summary>
    public string? ErrorCode =>
        Json.TryGetProperty("error", out var error) ? error.GetProperty("code").GetString() : null;
}
