namespace DynaDocs.Tests.Map;

using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// One case's environment for <c>dydo map</c> and <c>dydo survey</c>, every value they read set into a
/// scratch folder under <see cref="FixtureRoot"/>, and restored on dispose and on a failed setup:
/// <list type="bullet">
/// <item><c>LINEAR_API_KEY</c> is the fake's key and <c>DYDO_LINEAR_ENDPOINT</c> the fake Linear, so no
/// case reaches the real API, even a case whose key is then removed.</item>
/// <item><c>DYDO_MAP_CACHE_DIR</c> is a scratch folder; <c>HOME</c>, <c>XDG_DATA_HOME</c> and
/// <c>XDG_CONFIG_HOME</c> are scratch too, so a cache that ignored the override still lands in scratch
/// off Windows.</item>
/// <item><c>PATH</c> is one scratch folder whose <c>xdg-open</c> and <c>open</c> record the URL they get. Its own path
/// never holds PATH's separator, so a <c>:</c> in the real temp path cannot split it into an entry outside scratch
/// (DYD-3369). dydo searches no relative entry (DYD-4236).</item>
/// <item>Every proxy variable is cleared, and the process-wide <see cref="HttpClient.DefaultProxy"/>, which
/// .NET reads from them once, is no proxy until dispose, so dydo's own client reaches the fake directly.
/// Windows names variables in any case, so there each is saved once (DYD-3371).</item>
/// </list>
/// The working directory is the scratch project folder, so a case can show the command wrote nothing.
/// </summary>
internal sealed class LinearIsolation : IDisposable
{
    private static readonly string[] Proxies =
        ["HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "NO_PROXY", "http_proxy", "https_proxy", "all_proxy", "no_proxy"];

    private readonly Dictionary<string, string?> _saved =
        new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    private readonly string? _bin;
    private readonly string _original = Environment.CurrentDirectory;
    private readonly System.Net.IWebProxy _proxy = HttpClient.DefaultProxy;

    /// <param name="endpoint">The fake Linear.</param>
    /// <param name="parent">Where the scratch folder goes; the fixture root unless a proof needs another.</param>
    public LinearIsolation(Uri endpoint, string? parent = null)
    {
        Scratch = FixtureRoot.CreateFolder(parent ?? FixtureRoot.Path, "dydo-linear-");
        try
        {
            Cache = Path.Combine(Scratch, "cache");
            Project = Directory.CreateDirectory(Path.Combine(Scratch, "project")).FullName;
            _bin = FixtureRoot.CreateFolder(FixtureRoot.Path.Contains(Path.PathSeparator) ? "/tmp" : FixtureRoot.Path, "dydo-openers-");
            Opened = Path.Combine(Scratch, "opened.txt");
            foreach (var opener in new[] { "xdg-open", "open" })
                WriteOpener(Path.Combine(_bin, opener), Opened);

            Set("LINEAR_API_KEY", FakeLinear.Key);
            Set("DYDO_LINEAR_ENDPOINT", endpoint.AbsoluteUri);
            Set("DYDO_MAP_CACHE_DIR", Cache);
            Set("HOME", Directory.CreateDirectory(Path.Combine(Scratch, "home")).FullName);
            Set("XDG_DATA_HOME", Directory.CreateDirectory(Path.Combine(Scratch, "data")).FullName);
            Set("XDG_CONFIG_HOME", Directory.CreateDirectory(Path.Combine(Scratch, "config")).FullName);
            foreach (var proxy in Proxies)
                Set(proxy, null);
            HttpClient.DefaultProxy = new System.Net.WebProxy();
            Environment.CurrentDirectory = Project;
            Set("PATH", _bin);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public string Scratch { get; }

    public string Cache { get; } = "";

    public string Project { get; } = "";

    /// <summary>Where the fake browser opener writes each URL it is given.</summary>
    public string Opened { get; } = "";

    public void Set(string name, string? value)
    {
        _saved.TryAdd(name, Environment.GetEnvironmentVariable(name));
        Environment.SetEnvironmentVariable(name, value);
    }

    /// <summary>Every file under the scratch folder, with its bytes, for proving a command wrote nothing.</summary>
    public SortedDictionary<string, string> Listing() => new(
        Directory.GetFiles(Scratch, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(Scratch, path), path => Convert.ToBase64String(File.ReadAllBytes(path))),
        StringComparer.Ordinal);

    /// <summary>Every file under the cache folder.</summary>
    public string[] CacheFiles() =>
        Directory.Exists(Cache) ? Directory.GetFiles(Cache, "*", SearchOption.AllDirectories) : [];

    internal static void WriteOpener(string path, string record)
    {
        File.WriteAllText(path, $"#!/bin/sh\nprintf '%s\\n' \"$@\" >> '{record.Replace("'", "'\\''", StringComparison.Ordinal)}'\n");
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    public void Dispose()
    {
        Environment.CurrentDirectory = _original;
        HttpClient.DefaultProxy = _proxy;
        foreach (var (name, value) in _saved)
            Environment.SetEnvironmentVariable(name, value);
        _saved.Clear();
        LinkSafeDelete.DeleteTree(Scratch);
        if (_bin != null)
            LinkSafeDelete.DeleteTree(_bin);
    }
}
