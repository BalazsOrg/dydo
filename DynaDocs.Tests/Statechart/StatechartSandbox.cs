namespace DynaDocs.Tests.Statechart;

using System.Diagnostics;
using System.Security.Cryptography;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// One statechart row's machine: a scratch folder under <see cref="FixtureRoot"/> holding the
/// user's home, the XDG cache, data, state and config homes, a temp folder, a project and a
/// <see cref="Bin"/> that is the whole PATH. <see cref="Run"/> spawns the built dydo there, the
/// way a user meets <c>dydo statechart</c>, with every variable dydo, Node or Java would read
/// pointed into the scratch folder or cleared, and every HTTP and HTTPS request sent to a
/// <see cref="FakeDownloadServer"/> on the loopback address. So no row reads the machine's own
/// prerequisites, managed state or settings, and no row reaches the network.
/// </summary>
internal sealed class StatechartSandbox : IDisposable
{
    private static readonly string[] ClearedPrefixes = ["DYDO_", "GIT_", "XDG_", "NODE_", "NPM_", "JAVA_", "_JAVA_", "JDK_"];
    private static readonly string[] Cleared = ["JAVA", "TLA2TOOLS", "NO_PROXY", "no_proxy", "GH_REPO", "CLAUDE_CONFIG_DIR", "CODEX_HOME"];
    private static readonly string[] Proxies = ["HTTP_PROXY", "http_proxy", "HTTPS_PROXY", "https_proxy", "ALL_PROXY", "all_proxy"];
    private static readonly TimeSpan Bound = TimeSpan.FromMinutes(3);

    private readonly string _dll;

    // A temp folder FixtureRoot refuses (below a dydo.json, or the filesystem root) fails here,
    // before anything is allocated. A failed setup cleans up after itself.
    public StatechartSandbox(string dll)
    {
        RequireLinux();
        RequireSinglePathEntry(Path.GetTempPath());
        _dll = dll;
        Root = FixtureRoot.CreateFolder("dydo-statechart-");
        try
        {
            RequireSinglePathEntry(Root);
            RequireSocketFits(Temp);
            foreach (var folder in new[] { Home, Cache, Data, State, Config, Temp, Project, Bin })
                Directory.CreateDirectory(folder);
            Server = new FakeDownloadServer();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public string Root { get; }
    public string Home => Path.Combine(Root, "home");
    public string Cache => Path.Combine(Root, "cache");
    public string Data => Path.Combine(Root, "data");
    public string State => Path.Combine(Root, "state");
    public string Config => Path.Combine(Root, "config");
    public string Temp => Path.Combine(Root, "tmp");
    public string Project => Path.Combine(Root, "project");

    /// <summary>The spawned dydo's whole PATH: empty until a row writes a stand-in into it.</summary>
    public string Bin => Path.Combine(Root, "bin");

    public FakeDownloadServer Server { get; } = null!;

    /// <summary>
    /// Refuses a temp folder whose control sockets would not fit Linux's 108-byte <c>sun_path</c>. dydo
    /// names each socket <c>TMPDIR/CoreFxPipe_statechart-</c> plus 32 hex digits, and moves a longer one
    /// to the shared per-user <c>/tmp/dydo-statechart-UID</c>, outside every row. So a row refuses the
    /// root before anything starts, instead of letting dydo fall back.
    /// </summary>
    /// <summary>
    /// Refuses every platform but Linux before anything is allocated. Only there do HOME, the XDG homes and
    /// TMPDIR decide where dydo keeps its state. On Windows dydo takes all three managed roots from the
    /// user's LocalApplicationData, which the sandbox cannot redirect, so a row run there would extract into
    /// the machine's real profile.
    /// </summary>
    public static void RequireLinux()
    {
        if (!OperatingSystem.IsLinux())
            throw new PlatformNotSupportedException("The statechart rows confine dydo through Linux's HOME, XDG and TMPDIR only; " +
                "on this platform dydo would write to the user's real application data.");
    }

    /// <summary>
    /// Refuses a folder whose path, as given or with every link resolved, holds the PATH separator. The
    /// sandbox's <see cref="Bin"/> is the whole PATH, and dydo splits PATH at that separator, so such a
    /// folder would make dydo look for Node and Java in a sibling folder outside the row.
    /// </summary>
    public static void RequireSinglePathEntry(string folder)
    {
        foreach (var path in new[] { Path.GetFullPath(folder), Resolved(folder, 0) })
            if (path.Contains(Path.PathSeparator))
                throw new InvalidOperationException($"The statechart row's folder {folder} resolves to {path}, which holds " +
                    $"'{Path.PathSeparator}': as the sandbox PATH it would split into a sibling folder. Run the tests with a TMPDIR whose real path has none.");
    }

    // The path with each component's links followed to their final targets, as the filesystem will walk it.
    private static string Resolved(string path, int depth)
    {
        if (depth > 40) throw new InvalidOperationException("Too many links under the statechart row's folder: " + path);
        var full = Path.GetFullPath(path);
        var root = Path.GetPathRoot(full)!;
        var parts = full[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries);
        var current = root;
        for (var index = 0; index < parts.Length; index++)
        {
            current = Path.Combine(current, parts[index]);
            // Nothing past a missing component exists yet to follow.
            if (!Path.Exists(current)) return Path.Combine([current, .. parts.Skip(index + 1)]);
            if (new DirectoryInfo(current).ResolveLinkTarget(returnFinalTarget: true) is { } target)
                return Resolved(Path.Combine([target.FullName, .. parts.Skip(index + 1)]), depth + 1);
        }
        return current;
    }

    public static void RequireSocketFits(string temp)
    {
        var longest = Path.Combine(temp, "CoreFxPipe_statechart-" + new string('0', 32));
        if (System.Text.Encoding.UTF8.GetByteCount(longest) >= 108)
            throw new InvalidOperationException($"The statechart row's temp folder {temp} is too long for its control sockets; " +
                "dydo would move them to the shared /tmp/dydo-statechart-UID. Run the tests with a shorter TMPDIR.");
    }

    /// <summary>Where dydo keeps managed statechart state for this sandbox's user (XDG on Linux).</summary>
    public string ManagedRoot(string kind) => kind switch
    {
        "assets" => Path.Combine(Cache, "dydo", "statechart", "assets"),
        "deps" => Path.Combine(Data, "dydo", "statechart", "deps"),
        "state" => Path.Combine(State, "dydo", "statechart", "state"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "assets, deps or state")
    };

    /// <summary>Each variable the spawned dydo gets, or loses where the value is null.</summary>
    public IReadOnlyDictionary<string, string?> Variables()
    {
        var variables = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var name in Environment.GetEnvironmentVariables().Keys.Cast<string>())
            if (ClearedPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
                variables[name] = null;
        foreach (var name in Cleared) variables[name] = null;
        foreach (var name in Proxies) variables[name] = Server.Address;
        variables["HOME"] = Home;
        variables["XDG_CACHE_HOME"] = Cache;
        variables["XDG_DATA_HOME"] = Data;
        variables["XDG_STATE_HOME"] = State;
        variables["XDG_CONFIG_HOME"] = Config;
        variables["TMPDIR"] = Temp;
        variables["PATH"] = Bin;
        // The runtime's diagnostic socket in TMPDIR is the host's, not dydo's; without it a snapshot sees dydo's files only.
        variables["DOTNET_EnableDiagnostics"] = "0";
        return variables;
    }

    /// <summary>
    /// Spawns <c>dotnet dydo.dll statechart ARGS</c> in <paramref name="cwd"/> (the project by default), with
    /// <paramref name="extra"/> set on top of <see cref="Variables"/>, such as a row's <c>JAVA</c>.
    /// </summary>
    public (int ExitCode, string Stdout, string Stderr) Run(IEnumerable<string> arguments, string? cwd = null,
        IReadOnlyDictionary<string, string>? extra = null)
    {
        using var process = Start(arguments, cwd, extra);
        process.StandardInput.Close();
        return Finish(process, arguments);
    }

    /// <summary>Like <see cref="Run"/>, but returns the running dydo with its standard input still open.</summary>
    public Process Start(IEnumerable<string> arguments, string? cwd = null, IReadOnlyDictionary<string, string>? extra = null)
    {
        var start = new ProcessStartInfo(DotnetHost())
        {
            WorkingDirectory = cwd ?? Project,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var (name, value) in Variables())
            if (value == null) start.Environment.Remove(name);
            else start.Environment[name] = value;
        foreach (var (name, value) in extra ?? new Dictionary<string, string>()) start.Environment[name] = value;
        start.ArgumentList.Add(_dll);
        start.ArgumentList.Add("statechart");
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        return Process.Start(start)!;
    }

    /// <summary>Waits for a dydo <see cref="Start"/> spawned, within the bound, and returns what it printed.</summary>
    public static (int ExitCode, string Stdout, string Stderr) Finish(Process process, IEnumerable<string> arguments)
    {
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(Bound))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"dydo statechart {string.Join(' ', arguments)} ran past {Bound}");
        }
        process.WaitForExit();
        return (process.ExitCode, stdout.Result, stderr.Result);
    }

    /// <summary>
    /// Every entry under <paramref name="folder"/> (the whole sandbox by default) but the stand-ins'
    /// call logs, a file with its length and SHA-256, sorted by path.
    /// </summary>
    public IReadOnlyList<string> Snapshot(string? folder = null) =>
        Directory.EnumerateFileSystemEntries(folder ?? Root, "*", SearchOption.AllDirectories)
            .Where(path => !path.EndsWith(".calls", StringComparison.Ordinal))
            .Select(path => Path.GetRelativePath(Root, path) + (File.Exists(path) ? $" {new FileInfo(path).Length} {Hash(path)}" : "/"))
            .Order(StringComparer.Ordinal)
            .ToList();

    public void Dispose()
    {
        Server?.Dispose();
        try { Directory.Delete(Root, recursive: true); }
        catch (IOException) { /* a scratch folder another process still holds is left for the OS */ }
    }

    // The muxer the test host runs under; the sandbox PATH cannot find it.
    private static string DotnetHost()
    {
        var host = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        if (host != null && File.Exists(host)) return host;
        if (Path.GetFileNameWithoutExtension(Environment.ProcessPath) == "dotnet") return Environment.ProcessPath!;
        throw new InvalidOperationException("Cannot locate the dotnet host: DOTNET_HOST_PATH is unset and the test host is not dotnet.");
    }

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
}
