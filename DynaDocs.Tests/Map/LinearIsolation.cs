namespace DynaDocs.Tests.Map;

using DynaDocs.Services;
using DynaDocs.Tests.Integration.GuardHook;

internal sealed class LinearIsolation : IDisposable
{
    private static readonly string[] Proxies =
        ["HTTP_PROXY", "HTTPS_PROXY", "ALL_PROXY", "NO_PROXY", "http_proxy", "https_proxy", "all_proxy", "no_proxy"];

    private readonly Dictionary<string, string?> _saved =
        new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    private readonly string? _bin;
    private readonly string _original = Environment.CurrentDirectory;
    private readonly System.Net.IWebProxy _proxy = HttpClient.DefaultProxy;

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

    public string Opened { get; } = "";

    public void Set(string name, string? value)
    {
        _saved.TryAdd(name, Environment.GetEnvironmentVariable(name));
        Environment.SetEnvironmentVariable(name, value);
    }

    public SortedDictionary<string, string> Listing() => new(
        Directory.GetFiles(Scratch, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(Scratch, path), path => Convert.ToBase64String(File.ReadAllBytes(path))),
        StringComparer.Ordinal);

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
