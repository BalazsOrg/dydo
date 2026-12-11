namespace DynaDocs.Tests.Integration;

using DynaDocs.Services;

/// <summary>
/// Cases that each run real <c>dydo guard daemon</c> processes on endpoints of their own, disposed
/// with the case. Derived classes add [Collection("Integration")].
/// </summary>
public abstract class GuardDaemonTestBase : IntegrationTestBase, IAsyncLifetime
{
    protected static readonly TimeSpan ExitBound = TimeSpan.FromSeconds(30);

    private readonly List<GuardDaemonProcess> _daemons = [];

    protected string Record => Path.Combine(TestDir, ".git", "dydo", "guard-lift.log");

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        foreach (var daemon in _daemons)
            daemon.Dispose();
        return Task.CompletedTask;
    }

    protected static string NewEndpointDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "dydo-gd-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(directory);
        return directory;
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
