namespace DynaDocs.Tests.Statechart;

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// One statechart row's machine: a scratch folder under <see cref="FixtureRoot"/> holding the
/// user's home, the XDG cache, data, state and config homes, a temp folder, a project and a
/// <see cref="Bin"/> that is the whole PATH. <see cref="Run"/> spawns the built dydo there, the
/// way a user meets <c>dydo statechart</c>, with an environment of its own (<see cref="Variables"/>)
/// whose proxies all name a <see cref="FakeDownloadServer"/> on the loopback address. A folder or file a
/// row names by the runtime, the release or an answer of dydo comes from <see cref="Inside"/>; files
/// listed below such a folder are used as listed.
/// </summary>
internal sealed class StatechartSandbox : IDisposable
{
    // All a started dydo gets of the machine's own variables: how .NET picks and starts its runtime. None of them is a path.
    private static readonly string[] HandedOn = ["DOTNET_ROLL_FORWARD", "DOTNET_ROLL_FORWARD_TO_PRERELEASE", "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT"];
    public static readonly string[] Proxies = ["HTTP_PROXY", "http_proxy", "HTTPS_PROXY", "https_proxy", "ALL_PROXY", "all_proxy"];
    private static readonly TimeSpan Bound = TimeSpan.FromMinutes(3);

    private readonly string _dll;

    // A runtime name the lock does not name, and a temp folder FixtureRoot refuses (below a dydo.json, or the
    // filesystem root), fail here, before anything is allocated. A failed setup cleans up after itself.
    public StatechartSandbox(string dll)
    {
        RequireLinux();
        _ = StatechartRows.Rid;
        RequireSinglePathEntry(Path.GetTempPath());
        _dll = dll;
        Root = FixtureRoot.CreateFolder("dydo-statechart-");
        try
        {
            RequireSinglePathEntry(Bin);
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
    /// The path of <paramref name="parts"/> below <see cref="Root"/>, or a refusal before anything is created there. An
    /// absolute part replaces what comes before it, <c>..</c> climbs and a link leads away, so a runtime name, a path
    /// dydo prints or any other value the row did not write itself could otherwise name a file outside the row.
    /// </summary>
    public string Inside(params string[] parts)
    {
        var path = Path.GetFullPath(Path.Combine([Root, .. parts]));
        foreach (var reached in new[] { path, FixtureRoot.RealPath(path) })
            if (!reached.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidOperationException($"The statechart row's path {path} leads to {reached}, outside its own folder {Root}.");
        return path;
    }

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

    public static void RequireSinglePathEntry(string folder)
    {
        var resolved = FixtureRoot.RealPath(folder);
        if (folder.Contains(Path.PathSeparator) || resolved.Contains(Path.PathSeparator))
            throw new InvalidOperationException($"The statechart folder {folder} resolves to {resolved}. " +
                $"Use a TMPDIR without the PATH separator '{Path.PathSeparator}' in either path.");
    }

    /// <summary>
    /// Refuses a temp folder whose control sockets would not fit Linux's 108-byte <c>sun_path</c>. dydo
    /// names each socket <c>TMPDIR/CoreFxPipe_statechart-</c> plus 32 hex digits, and moves a longer one
    /// to the shared per-user <c>/tmp/dydo-statechart-UID</c>, outside every row. So a row refuses the
    /// root before anything starts, instead of letting dydo fall back.
    /// </summary>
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
        "assets" => Inside(Cache, "dydo", "statechart", "assets"),
        "deps" => Inside(Data, "dydo", "statechart", "deps"),
        "state" => Inside(State, "dydo", "statechart", "state"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "assets, deps or state")
    };

    /// <summary>
    /// The whole environment a started dydo gets: the row's own values, the running .NET's folder and the three words in
    /// <see cref="HandedOn"/>. It is built up from nothing, never by clearing what is known to be harmful: any variable of the
    /// machine may name a file, such as .NET's own trace and crash dump files.
    /// </summary>
    public IReadOnlyDictionary<string, string> Variables()
    {
        var variables = new Dictionary<string, string>(StringComparer.Ordinal) 
        {
            ["DOTNET_ROOT"] = DotnetRoot,
            ["DOTNET_RUNTIME_ID"] = StatechartRows.Rid
        };
        foreach (var name in HandedOn)
            if (Environment.GetEnvironmentVariable(name) is { } value) variables[name] = value;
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
        var start = Launch(Path.Combine(DotnetRoot, "dotnet"), [_dll, "statechart", .. arguments], cwd);
        foreach (var (name, value) in extra ?? new Dictionary<string, string>()) start.Environment[name] = value;
        return Process.Start(start)!;
    }

    /// <summary>A launch of <paramref name="program"/> that inherits nothing: its environment is <see cref="Variables"/>.</summary>
    public ProcessStartInfo Launch(string program, IEnumerable<string> arguments, string? cwd = null)
    {
        var start = new ProcessStartInfo(program, arguments)
        {
            WorkingDirectory = cwd ?? Project,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        start.Environment.Clear();
        foreach (var (name, value) in Variables()) start.Environment[name] = value;
        return start;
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

    // The .NET this test host runs on, found from the runtime it has loaded: a variable that names a host could name any program.
    private static string DotnetRoot { get; } = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", ".."));

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
}
