namespace DynaDocs.Services.Usage;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

/// <summary>
/// The only code that holds CLIProxyAPI's management key, and the only two calls it is approved for
/// (DYD-1146): list the accounts, and read one account's usage. The proxy puts the account's own token
/// into the second call, so dydo never sees it. The key goes to 127.0.0.1 alone: redirects are not
/// followed and an environment's HTTP proxy is not used.
/// </summary>
internal sealed class UsageProxyClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly UsageSource _source;

    public UsageProxyClient(UsageSource source)
    {
        _source = source;
        var key = source.ReadKey();
        _http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false, UseCookies = false })
        {
            BaseAddress = new Uri($"http://127.0.0.1:{source.Port}/v0/management/"),
            Timeout = Timeout.InfiniteTimeSpan, // SendAsync limits each call.
        };
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
    }

    /// <summary>Whether dydo knows where this provider reports an account's usage.</summary>
    public static bool Reads(string provider) => UsageUrl(provider) != null;

    public async Task<JsonDocument> ListAccountsAsync(CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "auth-files");
        var (status, body) = await SendAsync(request, ct);
        return status switch
        {
            HttpStatusCode.OK => Parse(body, "CLIProxyAPI sent an unreadable account list"),
            HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                throw new UsageUnavailableException($"CLIProxyAPI refused the management key (HTTP {(int)status})"),
            _ => throw new UsageUnavailableException($"CLIProxyAPI answered HTTP {(int)status} to the account list"),
        };
    }

    public async Task<JsonDocument> ReadUsageAsync(string provider, string authIndex, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "api-call");
        request.Content = new ByteArrayContent(UsageRequest(provider, authIndex));
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        var (status, body) = await SendAsync(request, ct);
        if (status != HttpStatusCode.OK)
            throw new UsageUnavailableException($"CLIProxyAPI answered HTTP {(int)status} to the usage request");

        const string unreadable = "the usage answer is unreadable";
        using var answer = Parse(body, unreadable);
        var providerStatus = answer.RootElement.Field("status_code").AsNumber();
        if (providerStatus is not 200)
        {
            throw new UsageUnavailableException(providerStatus switch
            {
                null => unreadable,
                429 => "the usage request answered HTTP 429 (rate limited)",
                { } code => $"the usage request answered HTTP {code:0}",
            });
        }

        return Parse(JsonBytes(answer.RootElement.Field("body").AsText()), unreadable);
    }

    public void Dispose() => _http.Dispose();

    // Undocumented provider endpoints, the ones Claude Code's /usage and Codex's usage screen read.
    private static string? UsageUrl(string provider) => provider switch
    {
        "claude" => "https://api.anthropic.com/api/oauth/usage",
        "codex" => "https://chatgpt.com/backend-api/wham/usage",
        _ => null,
    };

    private static byte[] UsageRequest(string provider, string authIndex)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteString("auth_index", authIndex);
            json.WriteString("method", "GET");
            json.WriteString("url", UsageUrl(provider));
            json.WriteStartObject("header");
            json.WriteString("Authorization", "Bearer $TOKEN$"); // The proxy fills in the account's token.
            if (provider == "claude")
                json.WriteString("anthropic-beta", "oauth-2025-04-20");
            json.WriteEndObject();
            json.WriteEndObject();
        }
        return buffer.ToArray();
    }

    private static byte[] JsonBytes(string? text) => System.Text.Encoding.UTF8.GetBytes(text ?? "");

    private static JsonDocument Parse(byte[] body, string problem)
    {
        try
        {
            return JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            throw new UsageUnavailableException(problem);
        }
    }

    private async Task<(HttpStatusCode Status, byte[] Body)> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(_source.Timeout);
        try
        {
            using var response = await _http.SendAsync(request, limit.Token);
            return (response.StatusCode, await response.Content.ReadAsByteArrayAsync(limit.Token));
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new UsageUnavailableException($"no answer within {_source.Timeout.TotalSeconds:0} seconds");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            throw new UsageUnavailableException($"CLIProxyAPI is not answering on 127.0.0.1:{_source.Port}");
        }
    }
}
