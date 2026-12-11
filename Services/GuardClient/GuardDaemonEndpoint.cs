namespace DynaDocs.Services.GuardClient;

using System.IO.Pipes;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

/// <summary>
/// Where one user's guard daemon listens, reachable only by that user: a Unix domain socket in a
/// directory of mode 0700 on Linux and macOS, a named pipe open to the current user only on Windows.
/// The directory also holds the lock that keeps the daemon single. A pipe name given explicitly wins
/// over the one derived from the directory. The daemon listens through GuardDaemonListening.
/// </summary>
public sealed class GuardDaemonEndpoint(string directory, string? pipeName = null)
{
    private const UnixFileMode UserOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;

    public string Directory { get; } = Path.GetFullPath(directory);

    public string SocketPath => Path.Combine(Directory, "guard.sock");

    /// <summary>Where the daemon answers liveness probes, outside its call queue.</summary>
    public string StatusSocketPath => Path.Combine(Directory, "guard.status.sock");

    public string LockPath => Path.Combine(Directory, "guard.lock");

    /// <summary>The process id of the daemon holding the lock, written before it listens.</summary>
    public string PidPath => Path.Combine(Directory, "guard.pid");

    // Pipe names share one machine-wide namespace, so the name carries what makes it the user's.
    public string PipeName { get; } = pipeName ?? "dydo-guard-" + Digest(Path.GetFullPath(directory));

    public string StatusPipeName => PipeName + "-status";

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

    /// <summary>
    /// Whether a daemon holds the lock: one serves, starts or exits here, so starting another is no use.
    /// The probe takes the lock for an instant; a daemon that starts in that instant exits, as it does
    /// beside any other, and the client starts another.
    /// </summary>
    public bool DaemonHoldsLock()
    {
        try
        {
            using var probe = new FileStream(LockPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException)
        {
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }

    public Task<Stream> ConnectAsync(TimeSpan timeout, CancellationToken cancel = default) =>
        ConnectAsync(SocketPath, PipeName, timeout, cancel);

    /// <summary>A connection to the daemon's liveness endpoint, which answers at once with its status.</summary>
    public Task<Stream> ConnectStatusAsync(TimeSpan timeout, CancellationToken cancel = default) =>
        ConnectAsync(StatusSocketPath, StatusPipeName, timeout, cancel);

    private static async Task<Stream> ConnectAsync(string socketPath, string pipeName, TimeSpan timeout, CancellationToken cancel)
    {
        if (OperatingSystem.IsWindows())
        {
            var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut,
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
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(socketPath), deadline.Token);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    [DllImport("libc", EntryPoint = "geteuid")]
    private static extern uint geteuid();
}
