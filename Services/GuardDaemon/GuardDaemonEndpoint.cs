namespace DynaDocs.Services.GuardDaemon;

using System.IO.Pipes;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// Where one user's guard daemon listens, reachable only by that user: a Unix domain socket in a
/// directory of mode 0700 on Linux and macOS, a named pipe open to the current user only on Windows.
/// The directory also holds the lock that keeps the daemon single.
/// </summary>
public sealed class GuardDaemonEndpoint(string directory)
{
    private const UnixFileMode UserOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    public string Directory { get; } = Path.GetFullPath(directory);

    public string SocketPath => Path.Combine(Directory, "guard.sock");

    public string LockPath => Path.Combine(Directory, "guard.lock");

    // Pipe names share one machine-wide namespace; the per-user directory makes the name per user.
    public string PipeName =>
        "dydo-guard-" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Directory)))[..16];

    /// <summary>
    /// This user's endpoint: under XDG_RUNTIME_DIR when it is set, which is the user's own; otherwise
    /// a per-user folder in the temp directory.
    /// </summary>
    public static GuardDaemonEndpoint ForUser()
    {
        if (OperatingSystem.IsWindows())
            return new(Path.Combine(Path.GetTempPath(), "dydo-guard"));
        var runtime = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        return !string.IsNullOrEmpty(runtime) && Path.IsPathRooted(runtime)
            ? new(Path.Combine(runtime, "dydo"))
            : new(Path.Combine(Path.GetTempPath(), $"dydo-{geteuid()}"));
    }

    public override string ToString() => OperatingSystem.IsWindows() ? $@"\\.\pipe\{PipeName}" : SocketPath;

    /// <summary>
    /// Creates the directory, or takes it over, at mode 0700. Setting the mode succeeds only for its
    /// owner, so a directory another user made is refused rather than used.
    /// </summary>
    public void PrepareDirectory()
    {
        var info = new DirectoryInfo(Directory);
        if (info.Exists && info.LinkTarget != null)
            throw new IOException($"The guard daemon directory is a symbolic link: {Directory}");
        if (OperatingSystem.IsWindows())
        {
            info.Create();
            return;
        }

        if (!info.Exists)
            System.IO.Directory.CreateDirectory(Directory, UserOnly);
        File.SetUnixFileMode(Directory, UserOnly);
    }

    /// <summary>Starts listening. The caller holds the lock, so a socket file already there is stale.</summary>
    internal IGuardDaemonListener Listen()
    {
        if (OperatingSystem.IsWindows())
            return new PipeListener(PipeName);

        File.Delete(SocketPath);
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            socket.Bind(new UnixDomainSocketEndPoint(SocketPath));
            File.SetUnixFileMode(SocketPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            socket.Listen(16);
            return new SocketListener(socket);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    public async Task<Stream> ConnectAsync(TimeSpan timeout, CancellationToken cancel = default)
    {
        if (OperatingSystem.IsWindows())
        {
            var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            try
            {
                await pipe.ConnectAsync(timeout, cancel);
                return pipe;
            }
            catch
            {
                await pipe.DisposeAsync();
                throw;
            }
        }

        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            deadline.CancelAfter(timeout);
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(SocketPath), deadline.Token);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>Removes the socket file; a no-op on Windows, where a pipe ends with its server.</summary>
    internal void RemoveSocket()
    {
        if (!OperatingSystem.IsWindows())
            File.Delete(SocketPath);
    }

    [DllImport("libc", EntryPoint = "geteuid")]
    private static extern uint geteuid();

    private sealed class SocketListener(Socket socket) : IGuardDaemonListener
    {
        public async Task<Stream> AcceptAsync(CancellationToken cancel) =>
            new NetworkStream(await socket.AcceptAsync(cancel), ownsSocket: true);

        public void Dispose() => socket.Dispose();
    }

    // One server instance at a time: the daemon serves its calls one by one. The first instance is
    // created as the first of its name, so a second daemon cannot answer under the same pipe.
    private sealed class PipeListener(string name) : IGuardDaemonListener
    {
        private bool _first = true;
        private NamedPipeServerStream? _waiting;

        public async Task<Stream> AcceptAsync(CancellationToken cancel)
        {
            var options = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;
            if (_first)
                options |= PipeOptions.FirstPipeInstance;
            _first = false;
            _waiting = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, options);
            try
            {
                await _waiting.WaitForConnectionAsync(cancel);
                var connected = _waiting;
                _waiting = null;
                return connected;
            }
            catch
            {
                _waiting?.Dispose();
                _waiting = null;
                throw;
            }
        }

        public void Dispose() => _waiting?.Dispose();
    }
}
