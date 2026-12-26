namespace DynaDocs.Tests.Integration.GuardCli;

using DynaDocs.Commands;
using DynaDocs.Services;

/// <summary>The fixture of <see cref="GuardLiftCommandTests"/>: its repository, its lift and its clock.</summary>
public sealed partial class GuardLiftCommandTests
{
    private async Task InitRepoAsync(bool initialised = false)
    {
        if (!initialised) await InitProjectAsync();
        Git(TestDir, "init", "-b", "main");
        Git(TestDir, "config", "user.name", "Test");
        Git(TestDir, "config", "user.email", "test@example.com");
        Git(TestDir, "config", "commit.gpgsign", "false");
        Git(TestDir, "add", "-A");
        Git(TestDir, "commit", "-m", "seed");
    }

    private static void Git(string directory, params string[] args) => PushedRepository.Git(directory, args);

    /// <summary>
    /// The user's lift, made at <paramref name="at"/> in UTC+1, or on the real clock when null. It runs
    /// only when the record lands in the case's own folders.
    /// </summary>
    private Task<CommandResult> LiftAsync(DateTimeOffset? at, params string[] arguments)
    {
        AssertTheRecordStaysInTheCase(arguments.Length > 1 ? arguments[1] : null);
        return RunAsync(GuardLiftCommand.Create(at == null ? null : new UserClock(at.Value)), arguments);
    }

    /// <summary>
    /// Stops the case before the command runs when its record would land outside the case's project
    /// and scratch folder. The record folder is asked of <see cref="GuardLift"/> itself, for the
    /// project and path the command will use, so it is the path the product resolves. On POSIX dydo
    /// reads a '\' in a temp folder's name as a separator, which can put that folder inside a
    /// neighbouring checkout (DYD-3359).
    /// </summary>
    private void AssertTheRecordStaysInTheCase(string? path)
    {
        var config = new ConfigService();
        var root = (path != null && Path.IsPathRooted(path) ? config.GetProjectRoot(Path.GetDirectoryName(Path.GetFullPath(path))) : null)
            ?? config.GetProjectRoot(Environment.CurrentDirectory);
        if (root == null)
            return;
        var lift = GuardLift.For(root, config, _ => false);
        var folder = (path == null ? lift : lift.Of(Path.GetFullPath(path, root))).RecordFolder;
        Assert.True(Within(folder, TestDir) || Within(folder, HostScratch),
            $"the lift would record at {folder}, outside the case's folders; run the tests with a TMPDIR whose path dydo reads as written");
    }

    // Whether path is folder or under it, as the platform compares paths.
    private static bool Within(string path, string folder)
    {
        var (p, f) = (SameFile(path)!.TrimEnd('/'), SameFile(folder)!.TrimEnd('/'));
        return p == f || p.StartsWith(f + "/", StringComparison.Ordinal);
    }

    private Task<CommandResult> WriteAsync(string path) =>
        RunAsync(GuardCommand.Create(), "--action", "write", "--path", path);

    private static void AssertAllowed(CommandResult result) =>
        Assert.True(result.ExitCode == 0, $"expected an allow: exit {result.ExitCode}\n{result.Stderr}");

    private static void AssertRefused(CommandResult result, string refusal)
    {
        Assert.True(result.ExitCode == 2, $"expected exit 2: exit {result.ExitCode}\n{result.Stderr}");
        Assert.StartsWith(refusal, result.Stderr);
    }

    private sealed class UserClock(DateTimeOffset now) : TimeProvider
    {
        private static readonly TimeZoneInfo PlusOne = TimeZoneInfo.CreateCustomTimeZone("dydo-test+1", TimeSpan.FromHours(1), "UTC+1", "UTC+1");

        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => PlusOne;
    }
}
