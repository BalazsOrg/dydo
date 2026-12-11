namespace DynaDocs.Tests.Integration;

using System.Globalization;
using System.Text.Json;
using DynaDocs.Services.GuardDaemon;

/// <summary>
/// The warm guard daemon (DR 075 §8, DYD-2394): each case runs a real <c>dydo guard daemon</c> on an
/// endpoint of its own. That it answers every guard call as <c>dydo guard</c> does is proven by the
/// guard suite run through it (<see cref="GuardDaemonSeam"/>); these cases hold what that run cannot.
/// </summary>
[Collection("Integration")]
public sealed class GuardDaemonTests : IntegrationTestBase, IAsyncLifetime
{
    private static readonly TimeSpan ExitBound = TimeSpan.FromSeconds(30);

    private readonly List<GuardDaemonProcess> _daemons = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        foreach (var daemon in _daemons)
            daemon.Dispose();
        return Task.CompletedTask;
    }

    [SkippableFact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2394 item 1, an endpoint only its user can reach: the socket sits in a directory of mode 0700, taken back to it when found open")]
    public void Endpoint_OnlyItsUserCanReachIt()
    {
        if (OperatingSystem.IsWindows())
            throw new SkipException("a named pipe has no file mode; Windows opens it to the current user only");
        var directory = NewEndpointDirectory();
        File.SetUnixFileMode(directory, (UnixFileMode)0b111_111_111);

        var daemon = Serve(directory);

        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute, File.GetUnixFileMode(directory));
        var socket = File.GetUnixFileMode(daemon.Endpoint.SocketPath);
        Assert.True((socket & ~(UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute)) == 0, $"socket mode {socket}");
    }

    [Fact]
    [Trait("Job", "contract: DYD-2394 item 1, a second daemon for the same user exits at once and the first keeps serving")]
    public async Task SecondDaemon_ExitsAtOnce_AndTheFirstKeepsServing()
    {
        var directory = NewEndpointDirectory();
        var first = Serve(directory);

        var second = Track(GuardDaemonProcess.Start(directory));

        Assert.False(second.WaitServing(), second.Log);
        Assert.True(second.WaitForExit(ExitBound) && second.Process.ExitCode == 0, $"exit {(second.Process.HasExited ? second.Process.ExitCode : "none")}: {second.Log}");
        Assert.Contains("already serves", second.Log);
        await first.GuardAsync("", "--action", "read", "--path", "notes.txt");
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2394 item 5, the daemon exits after its idle spell and removes its socket")]
    public void Idle_TheDaemonExits_AndRemovesItsSocket()
    {
        var daemon = Serve(NewEndpointDirectory(), "--idle-seconds", "1");

        Assert.True(daemon.WaitForExit(ExitBound), daemon.Log);
        Assert.Equal(0, daemon.Process.ExitCode);
        Assert.False(File.Exists(daemon.Endpoint.SocketPath), "the socket outlived the daemon");
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2394 item 5, a client of another dydo version is refused with its own code, and the daemon exits for the client to restart it")]
    public async Task AnotherVersionsClient_IsRefused_AndTheDaemonExits()
    {
        var daemon = Serve(NewEndpointDirectory());

        var reply = await daemon.SendAsync(GuardCall.FromThisProcess(["--action", "read", "--path", "notes.txt"], "") with { DydoVersion = "0.0.1" });

        Assert.Equal(GuardReplyStatus.VersionMismatch, reply.Status);
        Assert.True(daemon.WaitForExit(ExitBound), daemon.Log);
        Assert.False(File.Exists(daemon.Endpoint.SocketPath), "the socket outlived the daemon");
    }

    [Fact]
    [Trait("Job", "contract: DYD-2394 item 5, a killed daemon leaves its socket behind and the next daemon replaces it")]
    public async Task KilledDaemon_TheNextOneReplacesItsSocket()
    {
        var directory = NewEndpointDirectory();
        var killed = Serve(directory);
        killed.Process.Kill(entireProcessTree: true);
        Assert.True(killed.WaitForExit(ExitBound));
        Assert.True(OperatingSystem.IsWindows() || File.Exists(killed.Endpoint.SocketPath), "the kill left no stale socket to replace");

        var next = Serve(directory);

        (await next.GuardAsync("", "--action", "read", "--path", "notes.txt")).AssertSuccess();
    }

    [Fact]
    [Trait("Job", "contract: DR 075 §8 and DYD-2394 item 4, one daemon keeps each project root's state apart while it serves two roots in turn")]
    public async Task TwoProjects_ServedInTurn_EachKeepsItsOwnTiers()
    {
        var daemon = Serve(NewEndpointDirectory());
        var closed = await NewProjectAsync("closed", "## Off-Limits\n```\nnotes.txt\n```\n");
        var open = await NewProjectAsync("open", "## Off-Limits\n```\n.env\n```\n");

        for (var turn = 0; turn < 2; turn++)
        {
            Environment.CurrentDirectory = closed;
            (await daemon.GuardAsync("", "--action", "read", "--path", "notes.txt")).AssertExitCode(2);
            Environment.CurrentDirectory = open;
            (await daemon.GuardAsync("", "--action", "read", "--path", "notes.txt")).AssertSuccess();
        }
    }

    [Theory]
    [Trait("Job", "contract: DYD-2394 item 4, an edit to dydo.json, files-off-limits.md, a lift record or a host settings file binds the very next call")]
    [InlineData("dydo.json")]
    [InlineData("files-off-limits.md")]
    [InlineData("lift record")]
    [InlineData("host settings")]
    public async Task AnEdit_BindsTheNextCall(string edited)
    {
        var daemon = Serve(NewEndpointDirectory());
        await InitProjectAsync("none");
        var memory = Path.Combine(TestDir, "memory");
        string[] call = edited switch
        {
            "dydo.json" => ["--command", "risky-thing"],
            "files-off-limits.md" => ["--action", "read", "--path", "notes.txt"],
            "lift record" => ["--action", "edit", "--path", "dydo.json"],
            _ => ["--action", "write", "--path", Path.Combine(memory, "lesson.md")],
        };
        var before = (await daemon.GuardAsync("", call)).ExitCode;

        switch (edited)
        {
            case "dydo.json":
                var config = ReadFile("dydo.json").TrimEnd().TrimEnd('}');
                WriteFile("dydo.json", config + ", \"nudges\": [{ \"pattern\": \"risky-thing\", \"message\": \"No.\", \"severity\": \"block\" }] }");
                break;
            case "files-off-limits.md":
                WriteFile(Path.Combine("dydo", "files-off-limits.md"), "## Off-Limits\n```\nnotes.txt\n```\n".Replace("\n", Environment.NewLine));
                break;
            case "lift record":
                (await daemon.GuardAsync("", "lift", "30", "dydo.json")).AssertSuccess();
                break;
            default:
                WriteFile(Path.Combine(".claude", "settings.local.json"), JsonSerializer.Serialize(new Dictionary<string, string> { ["autoMemoryDirectory"] = memory }));
                break;
        }

        var after = (await daemon.GuardAsync("", call)).ExitCode;
        Assert.True((before, after) == (edited == "lift record" ? (2, 0) : (0, 2)), $"{edited}: exit {before} before the edit, {after} after");
    }

    [SkippableFact]
    [Trait("Job", "trap: DR 075 §8 and DYD-2394 item 4, the time zone and culture are process-wide caches: each call gets its own client's, not the last call's")]
    public async Task EachCall_HasItsOwnClientsTimeZoneAndCulture()
    {
        Skip.If(OperatingSystem.IsWindows(), "TZ names a POSIX time zone");
        var daemon = Serve(NewEndpointDirectory());
        await InitProjectAsync("none");

        for (var turn = 0; turn < 2; turn++)
        {
            var utc = await LiftUntilAsync(daemon, "UTC", "en-US");
            var tokyo = await LiftUntilAsync(daemon, "Asia/Tokyo", "th-TH");

            Assert.Matches(@"^  Until: 20\d\d-\d\d-\d\d \d\d:\d\d:\d\d \+00:00 local", utc);
            Assert.Matches(@"^  Until: 25\d\d-\d\d-\d\d \d\d:\d\d:\d\d \+09:00 local", tokyo);
        }
    }

    [SkippableFact]
    [Trait("Job", "trap: DYD-1898 the post-write hook from a deleted working directory, which the daemon answers in a directory that is gone too")]
    public async Task PostWrite_FromADeletedWorkingDirectory_ExitsZeroAndStillNudges()
    {
        Skip.If(OperatingSystem.IsWindows(), "Windows cannot delete a working directory");
        var daemon = Serve(NewEndpointDirectory());
        await InitProjectAsync("none");
        WriteFile(Path.Combine("skills", "grill", "SKILL.md"), "# Grill\n<!-- Adapted from someone/skills grill at 0123456 (MIT). -->\n");
        var payload = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            ["session_id"] = TestSessionId,
            ["hook_event_name"] = "PostToolUse",
            ["tool_name"] = "Write",
            ["tool_input"] = new Dictionary<string, string> { ["file_path"] = Path.Combine(TestDir, "skills", "grill", "SKILL.md") },
            ["cwd"] = TestDir,
        });

        var reply = await daemon.SendAsync(GuardCall.FromThisProcess(["--host", "claude", "--post-write"], payload) with { Cwd = "" });

        Assert.True(reply is { Status: GuardReplyStatus.Answered, ExitCode: 0 }, $"{reply.Status}, exit {reply.ExitCode}: {reply.Stderr}");
        Assert.Contains("skills/grill/SKILL.md:2:", reply.Stdout);
    }

    [Fact]
    [Trait("Job", "contract: DYD-2394 item 3, a guard that throws still gives the process back its directory, environment, console and culture")]
    public async Task AGuardThatThrows_LeavesTheProcessAsItWas()
    {
        var elsewhere = Path.Combine(TestDir, "elsewhere");
        Directory.CreateDirectory(elsewhere);
        var call = GuardCall.FromThisProcess([], "payload") with
        {
            Cwd = elsewhere,
            Environment = [new("DYDO_DAEMON_PROBE", "set")],
            Culture = "th-TH",
            UiCulture = "th-TH",
        };
        var before = Snapshot();
        string? inside = null;

        var reply = await GuardInvocation.RunAsync(call, async _ =>
        {
            await Task.Yield();
            inside = $"{Environment.CurrentDirectory} {Environment.GetEnvironmentVariable("DYDO_DAEMON_PROBE")} {CultureInfo.CurrentCulture.Name} {await Console.In.ReadToEndAsync()}";
            throw new InvalidOperationException("the guard broke");
        });

        Assert.Equal($"{Path.GetFullPath(elsewhere)} set th-TH payload", inside);
        Assert.Equal(GuardReplyStatus.Unserved, reply.Status);
        Assert.Equal(before, Snapshot());
    }

    private static string Snapshot()
    {
        var environment = Environment.GetEnvironmentVariables().Keys.Cast<string>().Order(StringComparer.Ordinal)
            .Select(name => $"{name}={Environment.GetEnvironmentVariable(name)}");
        return string.Join("\n", (string[])[Environment.CurrentDirectory, CultureInfo.CurrentCulture.Name, CultureInfo.CurrentUICulture.Name,
            Console.In.GetHashCode().ToString(), Console.Out.GetHashCode().ToString(), Console.Error.GetHashCode().ToString(), .. environment]);
    }

    private async Task<string> LiftUntilAsync(GuardDaemonProcess daemon, string zone, string culture)
    {
        var call = GuardCall.FromThisProcess(["lift", "30"], "");
        var reply = await daemon.SendAsync(call with
        {
            Environment = [.. call.Environment.Where(variable => variable.Key != "TZ"), new("TZ", zone)],
            Culture = culture,
            UiCulture = culture,
        });
        Assert.True(reply is { Status: GuardReplyStatus.Answered, ExitCode: 0 }, $"{reply.Status}, exit {reply.ExitCode}: {reply.Stderr}");
        return reply.Stdout.Split(Environment.NewLine).Single(line => line.StartsWith("  Until: ", StringComparison.Ordinal));
    }

    private async Task<string> NewProjectAsync(string name, string offLimits)
    {
        var project = Path.Combine(TestDir, name);
        Directory.CreateDirectory(project);
        Environment.CurrentDirectory = project;
        await InitProjectAsync("none");
        File.WriteAllText(Path.Combine(project, "dydo", "files-off-limits.md"), offLimits.Replace("\n", Environment.NewLine));
        return project;
    }

    private string NewEndpointDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "dydo-gd-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(directory);
        return directory;
    }

    private GuardDaemonProcess Serve(string directory, params string[] options)
    {
        var daemon = Track(GuardDaemonProcess.Start(directory, options));
        Assert.True(daemon.WaitServing(), daemon.Log);
        return daemon;
    }

    private GuardDaemonProcess Track(GuardDaemonProcess daemon)
    {
        _daemons.Add(daemon);
        return daemon;
    }
}
