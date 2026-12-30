namespace DynaDocs.Tests.Usage;

using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

internal sealed class FakeUsageProxy : IDisposable
{
    private readonly LoopbackServer _server;
    private readonly ConcurrentQueue<ProxyCall> _calls = new();
    private readonly CancellationTokenSource _closing = new();
    private readonly List<object> _accounts = [];
    private readonly Dictionary<string, (int Status, string Body, TimeSpan Delay)> _usage = [];

    public FakeUsageProxy() => _server = new LoopbackServer(RespondAsync);

    public int Port => _server.Port;

    public ProxyCall[] Calls => [.. _calls];

    public (int Status, string Body, string? Location)? ListAnswer { get; set; }

    public FakeUsageProxy Account(
        string index, string provider, string usage, int status = 200, bool disabled = false,
        string? coolingUntil = null, TimeSpan delay = default)
    {
        var entry = new Dictionary<string, object?>
        {
            ["id"] = $"{index}-private-id",
            ["auth_index"] = index,
            ["name"] = $"{index}@private.example.json",
            ["provider"] = provider,
            ["label"] = $"{index}@private.example",
            ["email"] = $"{index}@private.example",
            ["account"] = $"{index}@private.example",
            ["status_message"] = $"private message for {index}@private.example",
            ["disabled"] = disabled,
            ["unavailable"] = coolingUntil != null,
        };
        if (!string.IsNullOrEmpty(coolingUntil))
            entry["next_retry_after"] = coolingUntil;
        _usage[index] = (status, usage, delay);
        return Listed(entry);
    }

    public FakeUsageProxy NotCooling()
    {
        ((Dictionary<string, object?>)_accounts[^1])["unavailable"] = false;
        return this;
    }

    public FakeUsageProxy Listed(object entry)
    {
        _accounts.Add(entry);
        return this;
    }

    private async Task RespondAsync(HttpListenerContext context)
    {
        try
        {
            using var reader = new StreamReader(context.Request.InputStream, Encoding.UTF8);
            var call = new ProxyCall(context.Request.HttpMethod, context.Request.RawUrl!,
                context.Request.Headers["Authorization"], await reader.ReadToEndAsync());
            _calls.Enqueue(call);

            var (status, body, location) = await AnswerAsync(call);
            context.Response.StatusCode = status;
            if (location != null)
                context.Response.RedirectLocation = location;
            var bytes = Encoding.UTF8.GetBytes(body);
            context.Response.ContentLength64 = bytes.Length;
            await context.Response.OutputStream.WriteAsync(bytes);
            context.Response.Close();
        }
        catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or OperationCanceledException)
        {
        }
    }

    private async Task<(int Status, string Body, string? Location)> AnswerAsync(ProxyCall call)
    {
        if (call.Target == "/v0/management/auth-files")
            return ListAnswer ?? (200, JsonSerializer.Serialize(new { files = _accounts }), null);
        if (call.Target != "/v0/management/api-call")
            return (404, "{}", null);

        using var request = JsonDocument.Parse(call.Body);
        var (status, body, delay) = _usage[request.RootElement.GetProperty("auth_index").GetString()!];
        await Task.Delay(delay, _closing.Token);
        return (200, JsonSerializer.Serialize(new { status_code = status, header = new { }, body }), null);
    }

    public void Dispose()
    {
        _closing.Cancel();
        _server.Dispose();
        _closing.Dispose();
    }
}
