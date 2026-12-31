namespace DynaDocs.Tests.Statechart;

using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using DynaDocs.Tests.Integration.GuardHook;

internal sealed class StatechartSandbox : IDisposable
{
    private static readonly string[] HandedOn = ["DOTNET_ROLL_FORWARD", "DOTNET_ROLL_FORWARD_TO_PRERELEASE", "DOTNET_SYSTEM_GLOBALIZATION_INVARIANT"];
    public static readonly string[] Proxies = ["HTTP_PROXY", "http_proxy", "HTTPS_PROXY", "https_proxy", "ALL_PROXY", "all_proxy"];
    private static readonly TimeSpan Bound = TimeSpan.FromMinutes(3);

    private readonly string _dll;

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

    public string Bin => Path.Combine(Root, "bin");

    public FakeDownloadServer Server { get; } = null!;

    public string Inside(params string[] parts)
    {
        var path = Path.GetFullPath(Path.Combine([Root, .. parts]));
        foreach (var reached in new[] { path, FixtureRoot.RealPath(path) })
            if (!reached.StartsWith(Root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                throw new InvalidOperationException($"The statechart row's path {path} leads to {reached}, outside its own folder {Root}.");
        return path;
    }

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

    public static void RequireSocketFits(string temp)
    {
        var longest = Path.Combine(temp, "CoreFxPipe_statechart-" + new string('0', 32));
        if (System.Text.Encoding.UTF8.GetByteCount(longest) >= 108)
            throw new InvalidOperationException($"The statechart row's temp folder {temp} is too long for its control sockets; " +
                "dydo would move them to the shared /tmp/dydo-statechart-UID. Run the tests with a shorter TMPDIR.");
    }

    public string ManagedRoot(string kind) => kind switch
    {
        "assets" => Inside(Cache, "dydo", "statechart", "assets"),
        "deps" => Inside(Data, "dydo", "statechart", "deps"),
        "state" => Inside(State, "dydo", "statechart", "state"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "assets, deps or state")
    };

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
        variables["DOTNET_EnableDiagnostics"] = "0";
        return variables;
    }

    public (int ExitCode, string Stdout, string Stderr) Run(IEnumerable<string> arguments, string? cwd = null,
        IReadOnlyDictionary<string, string>? extra = null)
    {
        using var process = Start(arguments, cwd, extra);
        process.StandardInput.Close();
        return Finish(process, arguments);
    }

    public Process Start(IEnumerable<string> arguments, string? cwd = null, IReadOnlyDictionary<string, string>? extra = null)
    {
        var start = Launch(Path.Combine(DotnetRoot, "dotnet"), [_dll, "statechart", .. arguments], cwd);
        foreach (var (name, value) in extra ?? new Dictionary<string, string>()) start.Environment[name] = value;
        return Process.Start(start)!;
    }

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
        catch (IOException) { }
    }

    private static string DotnetRoot { get; } = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", "..", ".."));

    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
}
