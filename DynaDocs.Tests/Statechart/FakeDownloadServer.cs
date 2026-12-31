namespace DynaDocs.Tests.Statechart;

using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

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

    public string Address => $"http://127.0.0.1:{Port}";

    public IReadOnlyList<string> Requests => _requests.ToArray();

    public string Serve(string path, byte[] bytes)
    {
        if (!path.StartsWith('/')) path = "/" + path;
        _files[path] = bytes;
        return Address + path;
    }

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
        catch (AggregateException) { }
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
