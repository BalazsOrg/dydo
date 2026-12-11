namespace DynaDocs.Services.GuardDaemon;

using System.IO.Pipes;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// Where one user's guard daemon listens, reachable only by that user: a Unix domain socket in a
/// directory of mode 0700 on Linux and macOS, a named pipe open to the current user only on Windows.
/// The directory also holds the lock that keeps the daemon single. A pipe name given explicitly wins
/// over the one derived from the directory.
/// </summary>
public sealed class GuardDaemonEndpoint(string directory, string? pipeName = null)
{
    private const UnixFileMode UserOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    public string Directory { get; } = Path.GetFullPath(directory);

    public string SocketPath => Path.Combine(Directory, "guard.sock");

    public string LockPath => Path.Combine(Directory, "guard.lock");

    // Pipe names share one machine-wide namespace, so the name carries what makes it the user's.
    public string PipeName { get; } = pipeName ?? "dydo-guard-" + Digest(Path.GetFullPath(directory));

    /// <summary>
    /// This user's endpoint, named after the OS user and nothing in the environment, so every process
    /// of the user finds the same daemon whatever its TMPDIR, XDG_RUNTIME_DIR or HOME: /tmp/dydo-&lt;euid&gt;
    /// on Linux and macOS, and on Windows a pipe named after the user's SID, with its lock under the
    /// user's local application data.
    /// </summary>
    public static GuardDaemonEndpoint ForUser()
    {
        if (!OperatingSystem.IsWindows())
            return new(Path.Combine("/tmp", $"dydo-{geteuid()}"));

        var user = System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName;
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        return new(Path.Combine(local, "dydo", "guard"), "dydo-guard-" + Digest(user));
    }

    private static string Digest(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];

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
