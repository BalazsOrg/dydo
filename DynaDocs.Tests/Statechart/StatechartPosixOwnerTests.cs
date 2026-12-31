namespace DynaDocs.Tests.Statechart;

using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using DynaDocs.Services.Statechart;
using DynaDocs.Tests.EndToEnd;
using Dytest.TestTags;
using static StatechartRows;

[Collection("StatechartProcess")]
public sealed class StatechartPosixOwnerTests : IDisposable
{
    private readonly StatechartProcessEnvironment _environment;
    private readonly StatechartSandbox _sandbox;
    private readonly string _dydo;

    public StatechartPosixOwnerTests(EndToEndFixture fixture)
    {
        _sandbox = new StatechartSandbox(fixture.DllPath);
        _dydo = Path.Combine(Path.GetDirectoryName(fixture.DllPath)!, "dydo");
        _environment = new StatechartProcessEnvironment(_sandbox);
    }

    public void Dispose()
    {
        _environment.Dispose();
        _sandbox.Dispose();
    }

    private string Scratch => Directory.CreateDirectory(Path.Combine(_sandbox.Root, "scratch")).FullName;

    private Task<PosixStatechartLifetime> LifetimeAsync() =>
        PosixStatechartLifetime.StartAsync(new ProcessStartInfo(_dydo), Scratch, Scratch, Scratch);

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §6 a registered check's scratch is cleaned once its group drains")]
    [Trait("Job", "contract: DR 062 §6 a registered check's scratch is cleaned once its group drains")]
    public async Task ADrainedLifetime_CleansItsScratch()
    {
        await using var lifetime = await LifetimeAsync();
        await lifetime.RegisterAsync();
        File.WriteAllText(_sandbox.Inside(lifetime.Stage, "owned-file"), "checking");

        Assert.True(await lifetime.CompleteAsync());

        Assert.Empty(StatechartLeftovers.Left(Scratch));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §6 the independent owner still drains and cleans when the public process lets go without completing")]
    [Trait("Job", "contract: DR 062 §6 the independent owner still drains and cleans when the public process lets go without completing")]
    public async Task ALostParent_StillDrainsAndCleansTheScratch()
    {
        var lifetime = await LifetimeAsync();
        await lifetime.RegisterAsync();
        File.WriteAllText(_sandbox.Inside(lifetime.Stage, "owned-file"), "checking");

        await lifetime.DisposeAsync();

        Assert.False(Directory.Exists(lifetime.Stage));
        Assert.False(Directory.Exists(lifetime.Temp));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §5 §6 a failed exec handoff is an error, and the owner still drains and cleans")]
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

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("the execution lock survives exec into the continued runtime")]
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
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §4 §6 the owner refuses a continued request outside its store before it acknowledges the handoff, and cleans up")]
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
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §5 §6 a handed-off request is completed with the runtime's verdict only after its group drains")]
    [Trait("Job", "contract: DR 062 §5 §6 a handed-off request is completed with the runtime's verdict only after its group drains")]
    public async Task AHandedOffRequest_RecordsItsVerdictOnlyAfterTheGroupDrains()
    {
        var (store, request, path) = SavedRequest();
        await using var session = await StatechartOwnerSession.StartAsync(_sandbox, Private, Scratch);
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
    [Feature("dydo.statechart"), EndToEndTest, Contract("dydo-commands-utilities.md statechart + DR 062 §5 only a drained checker's verdict 0 or 1 completes the request it was handed; any other result frame stops the owner and records nothing")]
    [InlineData("a verdict other than 0 or 1")]
    [InlineData("a request changed while checking")]
    [InlineData("a handoff that named no request")]
    [InlineData("a result before the drain")]
    [Trait("Job", "contract: dydo-commands-utilities.md statechart + DR 062 §5 only a drained checker's verdict 0 or 1 completes the request it was handed; any other result frame stops the owner and records nothing")]
    public async Task AnUnprovenResult_RecordsNoVerdict_AndStopsTheOwner(string kind)
    {
        var (store, request, path) = SavedRequest();
        await using var session = await StatechartOwnerSession.StartAsync(_sandbox, Private, Scratch);
        var nonce = session.Nonce;
        await session.RegisterAsync();
        var handed = kind == "a handoff that named no request" ? "-" : StatechartCleanup.Encode(path);
        await session.SendAsync($"handoff:{nonce}:{handed}");
        if (kind != "a result before the drain") await session.SendAsync("drain:" + nonce);
        Published(request);
        if (kind == "a request changed while checking") File.AppendAllText(path, " ");

        await session.SendAsync($"result:{nonce}:{(kind == "a verdict other than 0 or 1" ? 2 : 1)}");

        Assert.Null(store.Completed(path, request));
        Assert.Equal(2, await session.ExitAsync());
        Assert.False(Directory.Exists(session.Stage));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §6 the owner attaches a checking child only inside its group, and its drain stops that child")]
    [Trait("Job", "contract: DR 062 §6 the owner attaches a checking child only inside its group, and its drain stops that child")]
    public async Task TheDrain_StopsTheAttachedCheckingChild()
    {
        await using var session = await StatechartOwnerSession.StartAsync(_sandbox, Private, Scratch);
        var nonce = session.Nonce;
        await session.RegisterAsync();
        await session.SendAsync($"handoff:{nonce}:-");
        using var child = Process.Start(Private("__statechart-posix-child", session.Group.ToString(), "/bin/sh", "-c", "echo joined; exec /bin/cat"))!;
        await child.StandardOutput.ReadLineAsync();

        Assert.Equal($"attached:{nonce}:{child.Id}", await session.SendAsync($"attach:{nonce}:{child.Id}"));
        await session.SendAsync("drain:" + nonce);

        child.StandardInput.Close();
        await child.WaitForExitAsync();
        Assert.Equal(128 + 9, child.ExitCode);
        await session.SendAsync("complete:" + nonce);
        Assert.Equal(0, await session.ExitAsync());
    }

    [Theory]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §6 a malformed or foreign control frame, or a child outside the group, stops the owner before any release, and it cleans up")]
    [InlineData("handoff:{0}:a:b")]
    [InlineData("attach:{0}:checker")]
    [InlineData("attach:{0}:1")]
    [InlineData("go:{0}")]
    [Trait("Job", "contract: DR 062 §6 a malformed or foreign control frame, or a child outside the group, stops the owner before any release, and it cleans up")]
    public async Task AMalformedOrForeignControlFrame_StopsTheOwner(string frame)
    {
        await using var session = await StatechartOwnerSession.StartAsync(_sandbox, Private, Scratch);
        await session.RegisterAsync();
        if (frame.StartsWith("attach", StringComparison.Ordinal)) await session.SendAsync($"handoff:{session.Nonce}:-");

        await session.SendAsync(string.Format(frame, session.Nonce));

        Assert.Equal(2, await session.ExitAsync());
        Assert.False(Directory.Exists(session.Stage));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §6 losing the npm lifetime stops control, and the owner still drains and cleans")]
    [Trait("Job", "contract: DR 062 §6 losing the npm lifetime stops control, and the owner still drains and cleans")]
    public async Task LosingTheNpmLifetime_StopsControl_AndStillCleans()
    {
        await using var session = await StatechartOwnerSession.StartAsync(_sandbox, Private, Scratch, npmLifetime: true);
        await session.RegisterAsync();

        session.Owner.StandardInput.Close();

        Assert.Equal(2, await session.ExitAsync());
        Assert.False(Directory.Exists(session.Stage));
        Assert.False(Directory.Exists(session.Temp));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("a scratch path replaced after registration must be retained, foreign contents included, with a durable reason, even after the drain")]
    [Trait("Job", "trap: a scratch path replaced after registration must be retained, foreign contents included, with a durable reason, even after the drain")]
    public async Task AReplacedScratchPath_IsRetainedWithItsReason_EvenAfterTheDrain()
    {
        await using var session = await StatechartOwnerSession.StartAsync(_sandbox, Private, Scratch);
        var nonce = session.Nonce;
        await session.RegisterAsync();
        Directory.Move(session.Stage, session.Stage + "-moved");
        Directory.CreateDirectory(session.Stage);
        var foreign = Path.Combine(session.Stage, "foreign");
        File.WriteAllText(foreign, "not the owner's");

        Assert.Equal("drained:" + nonce, await session.SendAsync("drain:" + nonce));
        Assert.Null(await session.SendAsync("complete:" + nonce));

        Assert.Equal(2, await session.ExitAsync());
        Assert.Equal("not the owner's", File.ReadAllText(foreign));
        Assert.Contains(Journals(), journal => journal.Contains("retained: directory path identity changed; foreign replacement retained"));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §6 scratch reserved but never registered has no deletion authority: a lost parent leaves it, with a durable reason")]
    [Trait("Job", "contract: DR 062 §6 scratch reserved but never registered has no deletion authority: a lost parent leaves it, with a durable reason")]
    public async Task AReservedButUnregisteredScratch_IsRetainedWithItsReason()
    {
        await using var session = await StatechartOwnerSession.StartAsync(_sandbox, Private, Scratch);
        await session.ReserveAsync();

        Assert.Equal(2, await session.CloseAsync());

        Assert.True(Directory.Exists(session.Stage));
        Assert.True(Directory.Exists(session.Temp));
        Assert.Equal(2, Journals().Count(journal => journal.Contains("retained: unregistered: no deletion authority")));
    }

    [SkippableTheory]
    [Feature("dydo.statechart"), EndToEndTest, Trap("a temp folder the owner cannot use failed without a true cause or a remedy, and left its stage behind")]
    [InlineData("denied", "Permission denied")]
    [InlineData("missing", "No such file or directory")]
    [InlineData("a file", "Not a directory")]
    [InlineData("a link", "there is a link in its path")]
    [Trait("Job", "trap: a temp folder the owner cannot use failed without a true cause or a remedy, and left its stage behind (DYD-897, DYD-4633, DYD-4634)")]
    [UnsupportedOSPlatform("windows")]
    public async Task ATempFolderTheOwnerCannotUse_IsNamedWithItsCauseAndRemedy_AndLeavesNoStage(string kind, string cause)
    {
        Skip.If(kind == "denied" && Environment.IsPrivilegedProcess, "Root writes past a directory's mode.");
        var target = Directory.CreateDirectory(Path.Combine(_sandbox.Root, "target")).FullName;
        var temp = StatechartBadFolder.Make(kind, _sandbox.Root, target);
        await using var session = await StatechartOwnerSession.StartAsync(_sandbox, Private, Scratch, temp: temp);

        Assert.Null(await session.SendAsync("reserve:" + session.Nonce));

        Assert.Equal(2, await session.ExitAsync());
        Assert.Contains($"Cannot use the temporary directory {temp}: {cause}. {StatechartBadFolder.Remedy}", await session.ErrorsAsync());
        Assert.Empty(Directory.GetDirectories(target));
        Assert.Empty(StatechartLeftovers.Left(Scratch));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("a run whose owner could not make the working folders ended without saying so")]
    [Trait("Job", "trap: DYD-4633 a run whose owner could not make the working folders ended without saying so")]
    public async Task ALifetimeWhoseOwnerCannotMakeTheFolders_SaysWhereTheCauseIs()
    {
        await using var lifetime = await PosixStatechartLifetime.StartAsync(new ProcessStartInfo(_dydo), Scratch, Scratch, Path.Combine(_sandbox.Root, "missing"));

        var stopped = await Assert.ThrowsAsync<InvalidDataException>(lifetime.RegisterAsync);

        Assert.Equal("Could not create the working folders. Any cause is in the lines above.", stopped.Message);
    }

    [SkippableFact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("a denied stage folder must not be blamed on TMPDIR")]
    [Trait("Job", "trap: a denied stage folder must not be blamed on TMPDIR (DYD-897)")]
    [UnsupportedOSPlatform("windows")]
    public async Task ADeniedStageFolder_IsNamedWithoutTheTempDirRemedy()
    {
        Skip.If(Environment.IsPrivilegedProcess, "Root writes past a directory's mode.");
        var denied = StatechartBadFolder.Make("denied", _sandbox.Root, _sandbox.Root);
        await using var session = await StatechartOwnerSession.StartAsync(_sandbox, Private, Scratch, stage: denied);

        Assert.Null(await session.SendAsync("reserve:" + session.Nonce));

        Assert.Equal(2, await session.ExitAsync());
        Assert.Equal($"Cannot write to {denied}: Permission denied. Make that directory writable.\n", await session.ErrorsAsync());
    }

    private string[] Journals() => Directory.GetFiles(Scratch, "scratch-*.journal").Select(File.ReadAllText).ToArray();

    [Theory]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §6 a private ownership mode without a valid channel and nonce is a tool error that starts and writes nothing")]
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

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("a POSIX channel must not leave its socket file in the temp directory")]
    [Trait("Job", "trap: a POSIX channel must not leave its socket file in the temp directory")]
    public async Task AConnectedOwner_LeavesNoSocketFileInTheTempDirectory()
    {
        await using var session = await StatechartOwnerSession.StartAsync(_sandbox, Private, Scratch);

        Assert.False(File.Exists(Path.Combine(_sandbox.Temp, "CoreFxPipe_" + session.Name)));
        Assert.Equal(_sandbox.Temp, Path.TrimEndingDirectorySeparator(Path.GetTempPath()));
        await session.RegisterAsync();
        Assert.True(Directory.Exists(session.Stage));
    }

    private ProcessStartInfo Missing() =>
        new(Path.Combine(_sandbox.Root, "missing-runtime")) { WorkingDirectory = Environment.CurrentDirectory };

    private void Published(StatechartRequest request)
    {
        Directory.CreateDirectory(_sandbox.Inside(request.Output));
        File.WriteAllText(_sandbox.Inside(request.Output, "report.md"), "Bound breaks");
    }

    private static async Task<bool> ChildHolds(int descriptor)
    {
        using var child = Process.Start(new ProcessStartInfo("/bin/sh", ["-c", $"test -e /proc/self/fd/{descriptor}"]))!;
        await child.WaitForExitAsync();
        return child.ExitCode == 0;
    }

    private (StatechartRequests Store, StatechartRequest Request, string Path) SavedRequest()
    {
        Model(_sandbox);
        var store = Requests(_sandbox);
        var request = StatechartRequest.Capture([Spec, "--out", "chart"], _sandbox.Project, Assets, Rid);
        return (store, request, _sandbox.Inside(store.Save(request)));
    }

    private ProcessStartInfo Private(params string[] arguments) => _sandbox.Launch(_dydo, arguments);
}
