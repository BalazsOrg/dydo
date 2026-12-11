namespace DynaDocs.Services.GuardDaemon;

using System.IO.Pipes;
using System.Net.Sockets;
using DynaDocs.Services.GuardClient;

/// <summary>The daemon's side of its endpoint: listening on it, and removing the socket when it stops.</summary>
internal static class GuardDaemonListening
{
    /// <summary>Starts listening. The caller holds the lock, so a socket file already there is stale.</summary>
    public static IGuardDaemonListener Listen(this GuardDaemonEndpoint endpoint)
    {
        if (OperatingSystem.IsWindows())
            return new PipeListener(endpoint.PipeName);

        File.Delete(endpoint.SocketPath);
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            socket.Bind(new UnixDomainSocketEndPoint(endpoint.SocketPath));
            File.SetUnixFileMode(endpoint.SocketPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            socket.Listen(16);
            return new SocketListener(socket);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>Removes the socket file; a no-op on Windows, where a pipe ends with its server.</summary>
    public static void RemoveSocket(this GuardDaemonEndpoint endpoint)
    {
        if (!OperatingSystem.IsWindows())
            File.Delete(endpoint.SocketPath);
    }

    private sealed class SocketListener(Socket socket) : IGuardDaemonListener
    {
        public async Task<Stream> AcceptAsync(CancellationToken cancel) =>
            new NetworkStream(await socket.AcceptAsync(cancel), ownsSocket: true);

        public void Dispose() => socket.Dispose();
    }

    // One server instance at a time: the daemon serves its calls one by one. The first instance is
    // created at once as the first of its name, so a second daemon fails to listen under the same pipe.
    private sealed class PipeListener : IGuardDaemonListener
    {
        private readonly string _name;
        private NamedPipeServerStream? _waiting;

        public PipeListener(string name)
        {
            _name = name;
            _waiting = Create(PipeOptions.FirstPipeInstance);
        }

        public async Task<Stream> AcceptAsync(CancellationToken cancel)
        {
            var waiting = _waiting ??= Create(PipeOptions.None);
            try
            {
                await waiting.WaitForConnectionAsync(cancel);
                _waiting = null;
                return waiting;
            }
            catch
            {
                waiting.Dispose();
                _waiting = null;
                throw;
            }
        }

        public void Dispose() => _waiting?.Dispose();

        private NamedPipeServerStream Create(PipeOptions first) =>
            new(_name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly | first);
    }
}
