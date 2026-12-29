namespace DynaDocs.Tests.EndToEnd;

using System.Diagnostics;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// A scratch project the built CLI runs in: <c>dotnet dydo.dll</c> with scratch homes, as the in-process
/// cases have (<see cref="HostIsolation"/>), in a folder under <see cref="FixtureRoot"/>.
/// </summary>
internal sealed class EndToEndProject : IDisposable
{
    private readonly string _dllPath;
    private readonly string? _shell;
    private readonly string? _folder;
    // A temp folder FixtureRoot refuses, below a dydo.json or at the filesystem root, fails here,
    // loudly and before anything is allocated.
    private readonly HostIsolation _host = new(FixtureRoot.Path);

    // Nothing disposes an instance whose constructor threw, so a failed setup cleans up after itself.
    public EndToEndProject(EndToEndFixture fixture, string prefix, string? shell = null)
    {
        _dllPath = fixture.DllPath;
        _shell = shell;
        try
        {
            _folder = FixtureRoot.CreateFolder(prefix);
            var foreign = FixtureRoot.ConfigsDeciding(_folder).ToList();
            Assert.True(foreign.Count == 0, $"A dydo.json above the case's project would decide it: {string.Join(", ", foreign)}");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public string Folder => _folder!;

    /// <summary>The program that runs dydo.dll, and what stands before it: another .NET than the machine's, or options for its host.</summary>
    public IReadOnlyList<string> Launcher { get; set; } = ["dotnet"];

    public Dictionary<string, string> Variables { get; } = [];

    public void Dispose()
    {
        try { if (_folder != null) Directory.Delete(_folder, true); }
        catch (IOException) { /* a temp directory another process still holds is left for the OS */ }
        _host.Dispose();
    }

    public (int ExitCode, string Stdout, string Stderr) Run(string stdin, params string[] arguments)
    {
        var start = new ProcessStartInfo(Launcher[0])
        {
            WorkingDirectory = Folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var (name, value) in _host.Variables)
            if (value == null) start.Environment.Remove(name);
            else start.Environment[name] = value;
        if (_shell != null) start.Environment["SHELL"] = _shell;
        foreach (var (name, value) in Variables) start.Environment[name] = value;
        foreach (var argument in Launcher.Skip(1)) start.ArgumentList.Add(argument);
        start.ArgumentList.Add(_dllPath);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        process.StandardInput.Write(stdin);
        process.StandardInput.Close();
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return (process.ExitCode, stdout.Result, stderr.Result);
    }
}
