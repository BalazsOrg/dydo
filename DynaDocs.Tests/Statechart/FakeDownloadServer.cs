namespace DynaDocs.Tests.Statechart;

using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

/// <summary>
/// A download server on the loopback address only, for statechart rows that must never reach the
/// network. It serves the bytes a row registers, by path, and answers everything else with 404. It
/// is also the proxy every spawned dydo is given (<see cref="StatechartSandbox"/>): a plain request
/// in absolute form is served like any other, and an HTTPS tunnel (<c>CONNECT</c>) is refused. Every
/// request is logged, so a row can assert that dydo asked for nothing, or for exactly what it locked.
/// </summary>
internal sealed class FakeDownloadServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly ConcurrentDictionary<string, byte[]> _files = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<string> _requests = new();
    private readonly ConcurrentDictionary<string, bool> _undeclared = new(StringComparer.Ordinal);
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _loop;

    public FakeDownloadServer()
    {
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _loop = Task.Run(AcceptAsync);
    }

    public int Port { get; }

    /// <summary>The server's address, with no trailing slash: <c>http://127.0.0.1:PORT</c>.</summary>
    public string Address => $"http://127.0.0.1:{Port}";

    /// <summary>Each request line received, in order: <c>METHOD TARGET</c>.</summary>
    public IReadOnlyList<string> Requests => _requests.ToArray();

    /// <summary>Serves <paramref name="bytes"/> at <paramref name="path"/>; returns the URL that fetches them.</summary>
    public string Serve(string path, byte[] bytes)
    {
        if (!path.StartsWith('/')) path = "/" + path;
        _files[path] = bytes;
        return Address + path;
    }

    /// <summary>
    /// Like <see cref="Serve"/>, but the response declares no length: the body runs until the connection
    /// closes, so only a bound applied while reading can stop it.
    /// </summary>
    public string ServeUndeclared(string path, byte[] bytes)
    {
        var url = Serve(path, bytes);
        _undeclared[new Uri(url).AbsolutePath] = true;
        return url;
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
        try { _loop.Wait(TimeSpan.FromSeconds(10)); }
        catch (AggregateException) { /* the accept loop ends with the listener */ }
        _stop.Dispose();
    }

    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(_stop.Token); }
            catch (Exception error) when (error is OperationCanceledException or SocketException or ObjectDisposedException) { return; }
            _ = Task.Run(() => AnswerAsync(client));
        }
    }

    private async Task AnswerAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                var stream = client.GetStream();
                var head = await ReadHeadAsync(stream);
                if (head is null) return;
                var parts = head.Split(' ');
                var method = parts[0];
                var target = parts.Length > 1 ? parts[1] : "";
                _requests.Enqueue(method + " " + target);
                var path = Uri.TryCreate(target, UriKind.Absolute, out var uri) && uri.Scheme == "http" ? uri.AbsolutePath : target;
                if (method == "GET" && _files.TryGetValue(path, out var body))
                    await WriteAsync(stream, "200 OK", body, declared: !_undeclared.ContainsKey(path));
                else
                    await WriteAsync(stream, method == "CONNECT" ? "403 Forbidden" : "404 Not Found", []);
            }
            catch (Exception error) when (error is IOException or SocketException or ObjectDisposedException) { }
        }
    }

    // The request line of a request whose head ends at its first blank line; any body is ignored.
    private static async Task<string?> ReadHeadAsync(NetworkStream stream)
    {
        var head = new List<byte>();
        var one = new byte[1];
        while (head.Count < 64 * 1024 && await stream.ReadAsync(one) == 1)
        {
            head.Add(one[0]);
            if (head.Count >= 4 && head[^4] == '\r' && head[^3] == '\n' && head[^2] == '\r' && head[^1] == '\n')
                return Encoding.ASCII.GetString([.. head]).Split("\r\n")[0];
        }
        return null;
    }

    private static async Task WriteAsync(NetworkStream stream, string status, byte[] body, bool declared = true)
    {
        var length = declared ? $"Content-Length: {body.Length}\r\n" : "";
        var head = $"HTTP/1.1 {status}\r\n{length}Content-Type: application/octet-stream\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(head));
        await stream.WriteAsync(body);
        await stream.FlushAsync();
    }
}
