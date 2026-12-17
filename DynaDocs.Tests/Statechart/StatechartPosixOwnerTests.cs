namespace DynaDocs.Tests.Statechart;

using System.ComponentModel;
using System.Diagnostics;
using DynaDocs.Services.Statechart;
using DynaDocs.Tests.EndToEnd;
using static StatechartRows;

/// <summary>
/// The POSIX lifecycle of a check, at the boundary the checking runtime meets: the built dydo's
/// independent owner, driven over its control channel the way dydo's public process and, after the exec
/// handoff, the checking runtime drive it. Expected values come from DR 062 §5 and §6: checking runs
/// under native ownership with registered scratch and startup gates, only an authoritative drain
/// authorizes cleanup, and only a drained checker's verdict 0 or 1 completes a request. Linux only.
/// The publication of the chart itself is the skill's runtime's (<c>posix-lifetime.ts</c>), outside this area.
/// </summary>
[Collection("StatechartProcess")]
public sealed class StatechartPosixOwnerTests : IDisposable
{
    private static readonly string[] Homes = ["XDG_CACHE_HOME", "XDG_DATA_HOME", "XDG_STATE_HOME",
        "DYDO_STATECHART_ASSET_ROOT", "DYDO_STATECHART_DEPENDENCY_ROOT", "DYDO_STATECHART_STATE_ROOT"];
    private readonly Dictionary<string, string?> _saved = Homes.ToDictionary(name => name, Environment.GetEnvironmentVariable);
    private readonly StatechartSandbox _sandbox;
    private readonly string _dydo;

    // An owner a lifetime starts inherits this process's environment, so its request store is the sandbox's.
    public StatechartPosixOwnerTests(EndToEndFixture fixture)
    {
        _sandbox = new StatechartSandbox(fixture.DllPath);
        _dydo = Path.Combine(Path.GetDirectoryName(fixture.DllPath)!, "dydo");
        foreach (var name in Homes) Environment.SetEnvironmentVariable(name, null);
        Environment.SetEnvironmentVariable("XDG_CACHE_HOME", _sandbox.Cache);
        Environment.SetEnvironmentVariable("XDG_DATA_HOME", _sandbox.Data);
        Environment.SetEnvironmentVariable("XDG_STATE_HOME", _sandbox.State);
    }

    public void Dispose()
    {
        foreach (var (name, value) in _saved) Environment.SetEnvironmentVariable(name, value);
        _sandbox.Dispose();
    }

    private string Scratch => Directory.CreateDirectory(Path.Combine(_sandbox.Root, "scratch")).FullName;

    private Task<PosixStatechartLifetime> LifetimeAsync() =>
        PosixStatechartLifetime.StartAsync(new ProcessStartInfo(_dydo), Scratch, Scratch, Scratch);

    [Fact]
    [Trait("Job", "contract: DR 062 §6 a registered check's scratch is cleaned once its group drains")]
    public async Task ADrainedLifetime_CleansItsScratch()
    {
        await using var lifetime = await LifetimeAsync();
        await lifetime.RegisterAsync();
        File.WriteAllText(Path.Combine(lifetime.Stage, "owned-file"), "checking");

        Assert.True(await lifetime.CompleteAsync());

        // Its durable journals stay; no stage or temp directory does.
        Assert.Empty(StatechartLeftovers.Left(Scratch));
    }

    [Fact]
    [Trait("Job", "contract: DR 062 §6 the independent owner still drains and cleans when the public process lets go without completing")]
    public async Task ALostParent_StillDrainsAndCleansTheScratch()
    {
        var lifetime = await LifetimeAsync();
        await lifetime.RegisterAsync();
        File.WriteAllText(Path.Combine(lifetime.Stage, "owned-file"), "checking");

        await lifetime.DisposeAsync();

        Assert.False(Directory.Exists(lifetime.Stage));
        Assert.False(Directory.Exists(lifetime.Temp));
    }

    // The exec fails here, so the handoff returns its error and this process keeps the owner to drain and clean up.
    [Fact]
    [Trait("Job", "contract: DR 062 §5 §6 a failed exec handoff is an error, and the owner still drains and cleans")]
    public async Task AFailedHandoff_IsAnError_AndTheOwnerStillCleansUp()
    {
        await using var lifetime = await LifetimeAsync();
        await lifetime.RegisterAsync();

        await Assert.ThrowsAsync<Win32Exception>(() => lifetime.HandoffAsync(Missing(), null));

        Assert.True(await lifetime.CompleteAsync());
        Assert.False(Directory.Exists(lifetime.Stage));
        Assert.False(Directory.Exists(lifetime.Temp));
    }

    // A process started after the failed exec stands in for the runtime: the execution lock it would hold is open in it.
    [Fact]
    [Trait("Job", "trap: DYD-548 the execution lock survives exec into the continued runtime")]
    public async Task AContinuedHandoff_HandsTheRuntimeItsExecutionLock_AndAFailedOneRecordsNoVerdict()
    {
        var (store, request, path) = SavedRequest();
        using var executionLock = store.Lock(path);
        var descriptor = executionLock.SafeFileHandle.DangerousGetHandle().ToInt32();
        Assert.False(await ChildHolds(descriptor));
        await using var lifetime = await LifetimeAsync();
        await lifetime.RegisterAsync();

        await Assert.ThrowsAsync<Win32Exception>(() => lifetime.HandoffAsync(Missing(), new StatechartContinuation(path, executionLock)));

        Assert.True(await ChildHolds(descriptor));
        Assert.True(await lifetime.CompleteAsync());
        Assert.Null(store.Completed(path, request));
        Assert.False(Directory.Exists(lifetime.Stage));
    }

    [Fact]
    [Trait("Job", "contract: DR 062 §4 §6 the owner refuses a continued request outside its store before it acknowledges the handoff, and cleans up")]
    public async Task AContinuationOutsideTheOwnersStore_IsRefusedBeforeExec()
    {
        var foreign = Path.Combine(_sandbox.Root, "request.json");
        File.WriteAllText(foreign, "{}");
        using var executionLock = new FileStream(Path.Combine(_sandbox.Root, "execution.lock"), FileMode.CreateNew);
        await using var lifetime = await LifetimeAsync();
        await lifetime.RegisterAsync();

        await Assert.ThrowsAsync<InvalidDataException>(() => lifetime.HandoffAsync(Missing(), new StatechartContinuation(foreign, executionLock)));

        Assert.False(Directory.Exists(lifetime.Stage));
        Assert.False(Directory.Exists(lifetime.Temp));
    }

    [Fact]
    [Trait("Job", "contract: DR 062 §5 §6 a handed-off request is completed with the runtime's verdict only after its group drains")]
    public async Task AHandedOffRequest_RecordsItsVerdictOnlyAfterTheGroupDrains()
    {
        var (store, request, path) = SavedRequest();
        await using var session = await OwnerSession.StartAsync(this);
        var nonce = session.Nonce;
        await session.RegisterAsync();
        await session.SendAsync($"handoff:{nonce}:{StatechartCleanup.Encode(path)}");
        Published(request);

        Assert.Equal("drained:" + nonce, await session.SendAsync("drain:" + nonce));
        Assert.Null(store.Completed(path, request));
        Assert.Equal("result:" + nonce, await session.SendAsync($"result:{nonce}:1"));
        Assert.Equal(1, store.Completed(path, request));
        Assert.Equal("cleaned:" + nonce, await session.SendAsync("complete:" + nonce));
        Assert.Equal(0, await session.ExitAsync());
        Assert.False(Directory.Exists(session.Stage));
        Assert.False(Directory.Exists(session.Temp));
    }

    [Theory]
    [InlineData("a verdict other than 0 or 1")]
    [InlineData("a request changed while checking")]
    [InlineData("a handoff that named no request")]
    [InlineData("a result before the drain")]
    [Trait("Job", "contract: dydo-commands-utilities.md statechart + DR 062 §5 only a drained checker's verdict 0 or 1 completes the request it was handed; any other result frame stops the owner and records nothing")]
    public async Task AnUnprovenResult_RecordsNoVerdict_AndStopsTheOwner(string kind)
    {
        var (store, request, path) = SavedRequest();
        await using var session = await OwnerSession.StartAsync(this);
        var nonce = session.Nonce;
        await session.RegisterAsync();
        var handed = kind == "a handoff that named no request" ? "-" : StatechartCleanup.Encode(path);
        await session.SendAsync($"handoff:{nonce}:{handed}");
        if (kind != "a result before the drain") await session.SendAsync("drain:" + nonce);
        Published(request);
        if (kind == "a request changed while checking") File.AppendAllText(path, " ");

        await session.SendAsync($"result:{nonce}:{(kind == "a verdict other than 0 or 1" ? 2 : 1)}");

        // Read before waiting: an owner that wrongly accepted the frame would wait for the next one.
        Assert.Null(store.Completed(path, request));
        Assert.Equal(2, await session.ExitAsync());
        Assert.False(Directory.Exists(session.Stage));
    }

    [Fact]
    [Trait("Job", "contract: DR 062 §6 the owner attaches a checking child only inside its group, and its drain stops that child")]
    public async Task TheDrain_StopsTheAttachedCheckingChild()
    {
        await using var session = await OwnerSession.StartAsync(this);
        var nonce = session.Nonce;
        await session.RegisterAsync();
        await session.SendAsync($"handoff:{nonce}:-");
        using var child = Process.Start(Private("__statechart-posix-child", session.Group.ToString(), "/bin/sh", "-c", "echo joined; exec cat"))!;
        await child.StandardOutput.ReadLineAsync();

        Assert.Equal($"attached:{nonce}:{child.Id}", await session.SendAsync($"attach:{nonce}:{child.Id}"));
        await session.SendAsync("drain:" + nonce);

        // A child the drain did not stop ends at EOF with 0 instead of being killed.
        child.StandardInput.Close();
        await child.WaitForExitAsync();
        Assert.Equal(128 + 9, child.ExitCode);
        await session.SendAsync("complete:" + nonce);
        Assert.Equal(0, await session.ExitAsync());
    }

    [Theory]
    [InlineData("handoff:{0}:a:b")]
    [InlineData("attach:{0}:checker")]
    [InlineData("attach:{0}:1")]
    [InlineData("go:{0}")]
    [Trait("Job", "contract: DR 062 §6 a malformed or foreign control frame, or a child outside the group, stops the owner before any release, and it cleans up")]
    public async Task AMalformedOrForeignControlFrame_StopsTheOwner(string frame)
    {
        await using var session = await OwnerSession.StartAsync(this);
        await session.RegisterAsync();
        if (frame.StartsWith("attach", StringComparison.Ordinal)) await session.SendAsync($"handoff:{session.Nonce}:-");

        await session.SendAsync(string.Format(frame, session.Nonce));

        Assert.Equal(2, await session.ExitAsync());
        Assert.False(Directory.Exists(session.Stage));
    }

    [Fact]
    [Trait("Job", "contract: DR 062 §6 losing the npm lifetime stops control, and the owner still drains and cleans")]
    public async Task LosingTheNpmLifetime_StopsControl_AndStillCleans()
    {
        await using var session = await OwnerSession.StartAsync(this, npmLifetime: true);
        await session.RegisterAsync();

        session.Owner.StandardInput.Close();

        Assert.Equal(2, await session.ExitAsync());
        Assert.False(Directory.Exists(session.Stage));
        Assert.False(Directory.Exists(session.Temp));
    }

    [Theory]
    [InlineData("__statechart-posix-owner")]
    [InlineData("__statechart-posix-anchor")]
    [InlineData("__statechart-posix-child")]
    [Trait("Job", "contract: DR 062 §6 a private ownership mode without a valid channel and nonce is a tool error that starts and writes nothing")]
    public async Task APrivateModeWithoutAValidChannel_StartsNothing(string mode)
    {
        var before = _sandbox.Snapshot();
        using var process = Process.Start(Private(mode, "statechart-missing", "not-a-nonce"))!;
        var output = process.StandardOutput.ReadToEndAsync();
        var errors = process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();

        Assert.Equal(2, process.ExitCode);
        await errors;
        Assert.Equal("", await output);
        Assert.Equal(before, _sandbox.Snapshot());
    }

    // The socket path only serves the first connection; the connected pair no longer needs it.
    [Fact]
    [Trait("Job", "trap: a POSIX channel must not leave its socket file in the temp directory")]
    public async Task AConnectedOwner_LeavesNoSocketFileInTheTempDirectory()
    {
        await using var session = await OwnerSession.StartAsync(this);

        Assert.False(File.Exists(Path.Combine(Path.GetTempPath(), "CoreFxPipe_" + session.Name)));
        await session.RegisterAsync();
        Assert.True(Directory.Exists(session.Stage));
    }

    // A handoff enters the runtime's working directory before its exec. When the exec fails this process stays there,
    // so the row hands off from where it already is: a sandbox folder would vanish from under the test host.
    private ProcessStartInfo Missing() =>
        new(Path.Combine(_sandbox.Root, "missing-runtime")) { WorkingDirectory = Environment.CurrentDirectory };

    // A chart the runtime published into the request's output.
    private static void Published(StatechartRequest request)
    {
        Directory.CreateDirectory(request.Output);
        File.WriteAllText(Path.Combine(request.Output, "report.md"), "Bound breaks");
    }

    private static async Task<bool> ChildHolds(int descriptor)
    {
        using var child = Process.Start(new ProcessStartInfo("/bin/sh", ["-c", $"test -e /proc/self/fd/{descriptor}"]))!;
        await child.WaitForExitAsync();
        return child.ExitCode == 0;
    }

    // A request the owner's own store, under the sandbox's XDG homes, accepts at handoff.
    private (StatechartRequests Store, StatechartRequest Request, string Path) SavedRequest()
    {
        Model(_sandbox);
        var store = Requests(_sandbox);
        var request = StatechartRequest.Capture([Spec, "--out", "chart"], _sandbox.Project, Assets, Rid);
        return (store, request, store.Save(request));
    }

    // The built dydo in a private mode, under the sandbox's variables but this process's PATH, which finds the
    // dotnet runtime, and TMPDIR, where the control channel's socket is.
    private ProcessStartInfo Private(params string[] arguments)
    {
        var start = new ProcessStartInfo(_dydo)
        {
            WorkingDirectory = _sandbox.Project, UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        foreach (var (name, value) in _sandbox.Variables().Where(pair => pair.Key is not ("PATH" or "TMPDIR")))
            if (value == null) start.Environment.Remove(name);
            else start.Environment[name] = value;
        return start;
    }

    // Plays the public process and, after the handoff, the checking runtime against a real independent owner.
    private sealed class OwnerSession : IAsyncDisposable
    {
        private readonly PosixStatechartChannel _channel;
        private readonly Task<string> _errors;
        public Process Owner { get; }
        public string Nonce { get; }
        public int Group { get; }
        public string Stage { get; private set; } = "";
        public string Temp { get; private set; } = "";

        public string Name { get; private init; } = "";

        private OwnerSession(PosixStatechartChannel channel, Process owner, string nonce, int group)
        {
            _channel = channel;
            Owner = owner;
            Nonce = nonce;
            Group = group;
            _errors = owner.StandardError.ReadToEndAsync();
        }

        public static async Task<OwnerSession> StartAsync(StatechartPosixOwnerTests row, bool npmLifetime = false)
        {
            var name = "statechart-" + Guid.NewGuid().ToString("N");
            var nonce = Guid.NewGuid().ToString("N");
            var channel = PosixStatechartChannel.Listen(name);
            var scratch = row.Scratch;
            var start = row.Private("__statechart-posix-owner", name, nonce, scratch, scratch, scratch);
            if (npmLifetime) start.Environment["DYDO_STATECHART_NPM_LIFETIME"] = "1";
            var owner = Process.Start(start)!;
            await channel.AcceptAsync();
            var ready = (await channel.ReadAsync())!.Split(':');
            Assert.Equal(["ready", "1", nonce], ready[..3]);
            return new OwnerSession(channel, owner, nonce, int.Parse(ready[3])) { Name = name };
        }

        public async Task<string?> SendAsync(string frame)
        {
            await _channel.SendAsync(frame);
            return await _channel.ReadAsync();
        }

        public async Task RegisterAsync()
        {
            var created = (await SendAsync("reserve:" + Nonce))!.Split(':');
            Stage = StatechartCleanup.Decode(created[1]);
            Temp = StatechartCleanup.Decode(created[2]);
            await SendAsync("register:" + Nonce);
        }

        // Bounded only so a wrong owner, which keeps waiting for the next frame, fails the row instead of hanging the run.
        public async Task<int> ExitAsync()
        {
            await Owner.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(30));
            await _errors;
            return Owner.ExitCode;
        }

        // Control EOF settles an owner a failed assertion left running.
        public async ValueTask DisposeAsync()
        {
            _channel.Dispose();
            if (!Owner.WaitForExit(TimeSpan.FromSeconds(30))) Owner.Kill(entireProcessTree: true);
            await Owner.WaitForExitAsync();
            await _errors;
            Owner.Dispose();
        }
    }
}
