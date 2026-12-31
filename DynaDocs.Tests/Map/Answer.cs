namespace DynaDocs.Tests.Map;

using System.Net;
using System.Text.Json;

internal sealed record Answer(HttpStatusCode Status, string? MediaType, string Body)
{
    public JsonElement Json => JsonDocument.Parse(Body).RootElement;

    public string? ErrorCode =>
        Json.TryGetProperty("error", out var error) ? error.GetProperty("code").GetString() : null;
}
