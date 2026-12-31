namespace DynaDocs.Services.Map;

using System.Net;

internal sealed class MapServer(MapApi api, ViewerBundle viewer, Func<int>? portSource = null) : IDisposable
{
    private const int BindAttempts = 5;
    private const string Json = "application/json; charset=utf-8";

    private readonly Func<int> nextPort = SelectPortSource(portSource);

    private HttpListener listener = null!;

    public Uri Start()
    {
        for (var attempt = 1; ; attempt++)
        {
            var url = $"http://localhost:{nextPort()}/";
            // QUIRK(.NET): a failed Start disposes the HttpListener, so each attempt needs its own.
            var candidate = NetworkGate.Listener();
            candidate.Prefixes.Add(url);
            try
            {
                candidate.Start();
                listener = candidate;
                return new Uri(url);
            }
            catch (HttpListenerException) when (attempt < BindAttempts)
            {
            }
        }
    }

    public async Task RunAsync(CancellationToken ct)
    {
        using var stop = ct.Register(listener.Stop);
        var pending = new HashSet<Task>();
        try
        {
            while (true)
            {
                var context = await listener.GetContextAsync();
                pending.RemoveWhere(task => task.IsCompletedSuccessfully);
                pending.Add(RespondAsync(context, ct));
            }
        }
        catch (Exception) when (ct.IsCancellationRequested)
        {
        }
        finally
        {
            try { await Task.WhenAll(pending); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        }
    }

    public void Dispose() => listener?.Close();

    private static Func<int> SelectPortSource(Func<int>? portSource) => portSource ?? NetworkGate.FreeLoopbackPort;

    private async Task RespondAsync(HttpListenerContext context, CancellationToken ct)
    {
        var request = context.Request;
        var path = request.Url!.AbsolutePath;
        var (status, contentType, body) = await AnswerAsync(request.HttpMethod, path, request, ct);

        var response = context.Response;
        try
        {
            response.StatusCode = status;
            response.ContentType = contentType;
            response.ContentLength64 = body.Length;
            await response.OutputStream.WriteAsync(body, ct);
            response.Close();
        }
        catch (HttpListenerException)
        {
        }
    }

    private async Task<(int Status, string ContentType, byte[] Body)> AnswerAsync(
        string method, string path, HttpListenerRequest request, CancellationToken ct)
    {
        if (method != "GET")
            return (404, Json, MapApiException.NotFound($"dydo map answers GET only, not {method} {path}.").Envelope());

        if (path.StartsWith("/api/", StringComparison.Ordinal))
        {
            var (status, body) = await api.HandleAsync(path, request.QueryString, ct);
            return (status, Json, body);
        }

        return viewer.Find(path) is { } file
            ? (200, file.ContentType, file.Body)
            : (404, Json, MapApiException.NotFound($"No file {path}.").Envelope());
    }
}
