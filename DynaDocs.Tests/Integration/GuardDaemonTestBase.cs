namespace DynaDocs.Tests.Integration;

using DynaDocs.Services;
using DynaDocs.Services.GuardClient;

/// <summary>
/// Cases that each run real <c>dydo guard daemon</c> processes on endpoints of their own, disposed
/// with the case. Derived classes add [Collection("Integration")].
/// </summary>
public abstract class GuardDaemonTestBase : IntegrationTestBase, IAsyncLifetime
{
    protected static readonly TimeSpan ExitBound = TimeSpan.FromSeconds(30);

    /// <summary>A files-off-limits.md that closes the project's <c>secrets/</c> folder.</summary>
    protected const string SecretsOffLimits = "## Off-Limits\n```\nsecrets/**\n```\n";

    private readonly List<GuardDaemonProcess> _daemons = [];
    private readonly List<GuardDaemonLaunch> _launched = [];
    private readonly List<string> _endpoints = [];

    protected string Record => Path.Combine(TestDir, ".git", "dydo", "guard-lift.log");

    /// <summary>Every daemon a client of this case started, oldest first.</summary>
    protected IReadOnlyList<GuardDaemonLaunch> Launched
    {
        get
        {
            lock (_launched)
                return [.. _launched];
        }
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        foreach (var daemon in _daemons)
            daemon.Dispose();
        foreach (var launch in Launched)
            Stop(launch.Process);
        foreach (var endpoint in _endpoints)
            DeleteQuietly(endpoint);
        return Task.CompletedTask;
    }

    protected string NewEndpointDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "dydo-gd-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(directory);
        _endpoints.Add(directory);
        return directory;
    }

    /// <summary>Starts this build's <c>dydo guard daemon</c> serving <paramref name="directory"/>, as a client starts it.</summary>
    protected GuardDaemonLaunch LaunchDaemon(string directory, params string[] options)
    {
        var launch = GuardDaemonLaunch.Start("dotnet", [GuardDaemonProcess.DllPath, "guard", "daemon", "--dir", directory, .. options]);
        lock (_launched)
            _launched.Add(launch);
        return launch;
    }

    private static void Stop(System.Diagnostics.Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            process.WaitForExit(10_000);
        }
        catch (InvalidOperationException)
        {
            // Already gone.
        }
    }

    private static void DeleteQuietly(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    protected GuardDaemonProcess Serve(string directory, params string[] options)
    {
        var daemon = Track(GuardDaemonProcess.Start(directory, options));
        Assert.True(daemon.WaitServing(), daemon.Log);
        return daemon;
    }

    protected GuardDaemonProcess Track(GuardDaemonProcess daemon)
    {
        _daemons.Add(daemon);
        return daemon;
    }

    /// <summary>A dydo project in a new folder under the test directory, which becomes the working directory.</summary>
    protected async Task<string> NewProjectAsync(string name, string offLimits)
    {
        var project = Path.Combine(TestDir, name);
        Directory.CreateDirectory(project);
        Environment.CurrentDirectory = project;
        await InitProjectAsync("none");
        File.WriteAllText(Path.Combine(project, "dydo", "files-off-limits.md"), offLimits.Replace("\n", Environment.NewLine));
        return project;
    }

    protected async Task InitRepoAsync()
    {
        (await InitProjectAsync("none")).AssertSuccess();
        PushedRepository.Git(TestDir, "init", "-b", "main");
    }

    // The lift query as a hook in the project asks it: the project's off-limits tier answers first.
    protected GuardLift Lift()
    {
        var tiers = new OffLimitsService();
        tiers.LoadPatterns(TestDir);
        return GuardLift.For(TestDir, new ConfigService(), path => tiers.IsPathOffLimits(path) != null);
    }
}
