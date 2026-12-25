namespace DynaDocs.Tests;

using System.Net;
using System.Net.Sockets;

/// <summary>
/// The loopback HTTP server a fake service answers on. Every request goes to the fake at once, so slow
/// answers overlap, and <see cref="Dispose"/> returns only when each has been answered; a fault in one
/// surfaces there.
/// </summary>
internal sealed class LoopbackServer : IDisposable
{
    private readonly HttpListener _listener = new();
    private readonly Task _serving;

    public LoopbackServer(Func<HttpListenerContext, Task> respond)
    {
        Port = FreePort();
        _listener.Prefixes.Add($"http://127.0.0.1:{Port}/");
        _listener.Start();
        _serving = ServeAsync(respond);
    }

    public int Port { get; }

    /// <summary>A loopback port nothing listens on.</summary>
    public static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    public void Dispose()
    {
        _listener.Close();
        _serving.GetAwaiter().GetResult();
    }

    private async Task ServeAsync(Func<HttpListenerContext, Task> respond)
    {
        var pending = new List<Task>();
        while (await NextAsync() is { } context)
            pending.Add(respond(context));
        await Task.WhenAll(pending);
    }

    private async Task<HttpListenerContext?> NextAsync()
    {
        try
        {
            return await _listener.GetContextAsync();
        }
        catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException)
        {
            // Closing the listener faults the pending accept; that is the way out.
            return null;
        }
    }
}
