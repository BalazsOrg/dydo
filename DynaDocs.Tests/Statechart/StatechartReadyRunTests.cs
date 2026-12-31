namespace DynaDocs.Tests.Statechart;

using System.Runtime.Versioning;
using System.Text.Json.Nodes;
using DynaDocs.Services.Statechart;
using DynaDocs.Tests.EndToEnd;
using Dytest.TestTags;
using static StatechartRows;

[Collection("StatechartProcess")]
public sealed class StatechartReadyRunTests(EndToEndFixture fixture)
{
    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("dydo-commands-utilities.md resume + DR 062 §4 an approved resume installs the locked components, proves them ready with SANY and TLC, writes their receipts and continues the captured chart")]
    [Trait("Job", "contract: dydo-commands-utilities.md resume + DR 062 §4 an approved resume installs the locked components, proves them ready with SANY and TLC, writes their receipts and continues the captured chart")]
    public async Task AnApprovedResume_InstallsProvesReadyWritesReceiptsAndContinues()
    {
        using var rig = new StatechartReadyRig(fixture);
        var request = await rig.PlanAsync("--out", "chart");

        Assert.Equal(1, await rig.ResumeAsync(request));

        Assert.Equal(["GET /java/java.tar.gz", "GET /node/node.tar.gz", "GET /pele/pele.tgz", "GET /tlc/tla2tools.jar"],
            rig.Sandbox.Server.Requests.Order(StringComparer.Ordinal));
        Assert.Contains(rig.JavaCalls, call => call.Contains("tla2sany.SANY", StringComparison.Ordinal));
        Assert.Contains(rig.JavaCalls, call => call.Contains("dydo.statechart.LoopbackTlc", StringComparison.Ordinal));
        Assert.Single(rig.NodeCalls);
        Assert.Equal(4, rig.Receipts.Length);
        foreach (var receipt in rig.Receipts)
            Assert.Equal(rig.Assets.Release, JsonNode.Parse(File.ReadAllText(receipt))!["release"]!.GetValue<string>());
        Assert.Empty(Directory.GetFileSystemEntries(Path.GetDirectoryName(rig.Managed.Root)!, ".*-" + Rid + "-*"));
        var run = Assert.Single(rig.Runs);
        Assert.Equal(request, run.Continues);
        Assert.Equal(Path.Combine(rig.Sandbox.Project, "chart"), run.Request.Output);
        Assert.Equal(rig.Managed.Read(), run.Dependencies);
    }

    [Theory]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §4 §5 a resume whose installed components do not prove ready places none of them, starts no checker and keeps the request")]
    [InlineData("the renderer")]
    [InlineData("SANY")]
    [InlineData("TLC")]
    [Trait("Job", "contract: DR 062 §4 §5 a resume whose installed components do not prove ready places none of them, starts no checker and keeps the request")]
    public async Task AResumeWhoseComponentsDoNotProveReady_PlacesNothing_AndKeepsTheRequest(string failing)
    {
        using var rig = failing switch
        {
            "the renderer" => new StatechartReadyRig(fixture, render: 1),
            "SANY" => new StatechartReadyRig(fixture, sany: 1),
            _ => new StatechartReadyRig(fixture, tlc: "Error: Invariant Bound is violated.")
        };
        var request = await rig.PlanAsync();

        await Assert.ThrowsAsync<IOException>(() => rig.ResumeAsync(request));

        Assert.Equal(4, rig.Sandbox.Server.Requests.Count);
        Assert.Equal(["node", "java", "tlc", "pele"], StatechartManaged.Missing(rig.Managed.Read()));
        Assert.Empty(Directory.GetDirectories(Path.GetDirectoryName(rig.Managed.Root)!, ".install-*"));
        Assert.Empty(rig.Runs);
        Assert.True(File.Exists(request));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("dydo-commands-utilities.md statechart + DR 062 §1 a verified ready run checks without installing, downloading or saving a plan, and proves only the quick readiness")]
    [Trait("Job", "contract: dydo-commands-utilities.md statechart + DR 062 §1 a verified ready run checks without installing, downloading or saving a plan, and proves only the quick readiness")]
    public async Task AReadyRun_ChecksWithoutInstallingOrAskingAgain()
    {
        using var rig = new StatechartReadyRig(fixture);
        await rig.InstallAsync();
        var downloads = rig.Sandbox.Server.Requests.Count;
        var store = rig.Sandbox.Snapshot(rig.Sandbox.ManagedRoot("deps"));
        var saved = SavedRequests(rig.Sandbox);
        var java = rig.JavaCalls.Length;
        var node = rig.NodeCalls.Length;
        rig.Status = 0;
        using var output = new StringWriter();

        Assert.Equal(0, await rig.StartAsync(output, "--out", "ready"));

        Assert.Equal("", output.ToString());
        Assert.Equal(downloads, rig.Sandbox.Server.Requests.Count);
        Assert.Equal(store, rig.Sandbox.Snapshot(rig.Sandbox.ManagedRoot("deps")));
        Assert.Equal(saved, SavedRequests(rig.Sandbox));
        Assert.Equal(["-version", "-version"], rig.JavaCalls[java..]);
        Assert.Equal(node + 1, rig.NodeCalls.Length);
        var run = rig.Runs[^1];
        Assert.Null(run.Continues);
        Assert.Equal(rig.Managed.Read(), run.Dependencies);
    }

    [Theory]
    [Feature("dydo.statechart"), EndToEndTest, Contract("dydo-commands-utilities.md statechart only complete checker verdicts 0 and 1 complete a resumed request; any other status leaves it pending")]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    [Trait("Job", "contract: dydo-commands-utilities.md statechart only complete checker verdicts 0 and 1 complete a resumed request; any other status leaves it pending")]
    public async Task AResumedRun_RecordsOnlyVerdictsZeroAndOne(int status, bool recorded)
    {
        using var rig = new StatechartReadyRig(fixture) { Status = status };
        var request = await rig.PlanAsync();

        Assert.Equal(status, await rig.ResumeAsync(request));

        var store = new StatechartRequests(rig.Home, rig.Assets, Rid);
        var completed = store.Completed(request, store.Load(request, validateInputs: false));
        Assert.Equal(recorded ? status : null, completed);
        Assert.True(File.Exists(request));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 Consequences an update that keeps the lock re-verifies the install with SANY and TLC and re-stamps its receipts, with no download and no plan")]
    [Trait("Job", "contract: DR 062 Consequences an update that keeps the lock re-verifies the install with SANY and TLC and re-stamps its receipts, with no download and no plan")]
    public async Task AnUpdateThatKeepsTheLock_ReverifiesAndRestamps_WithoutDownloading()
    {
        using var rig = new StatechartReadyRig(fixture);
        await rig.InstallAsync();
        rig.AgeReceipts();
        var downloads = rig.Sandbox.Server.Requests.Count;
        var content = rig.Sandbox.Snapshot(rig.Managed.Root).Where(entry => !entry.Contains(".ready.json", StringComparison.Ordinal)).ToList();
        var java = rig.JavaCalls.Length;

        Assert.Equal(1, await rig.StartAsync(TextWriter.Null, "--out", "updated"));

        Assert.Equal(downloads, rig.Sandbox.Server.Requests.Count);
        Assert.Contains(rig.JavaCalls[java..], call => call.Contains("dydo.statechart.LoopbackTlc", StringComparison.Ordinal));
        foreach (var receipt in rig.Receipts)
        {
            var identity = JsonNode.Parse(File.ReadAllText(receipt))!;
            Assert.Equal(rig.Assets.Release, identity["release"]!.GetValue<string>());
            Assert.Equal(rig.Assets.Digest, identity["payload"]!.GetValue<string>());
        }
        Assert.Equal(content, rig.Sandbox.Snapshot(rig.Managed.Root).Where(entry => !entry.Contains(".ready.json", StringComparison.Ordinal)));
        Assert.Equal(2, rig.Runs.Count);
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("a run that waited on the install lock rescans before it re-stamps")]
    [Trait("Job", "trap: DYD-415 a run that waited on the install lock rescans before it re-stamps")]
    public async Task ARunThatWaitedOnTheInstallLock_FindsTheHoldersRestamp_AndDoesNothing()
    {
        using var rig = new StatechartReadyRig(fixture);
        await rig.InstallAsync();
        var current = rig.Receipts.ToDictionary(path => path, File.ReadAllText);
        rig.AgeReceipts();
        var parent = Path.GetDirectoryName(rig.Managed.Root)!;
        var java = rig.JavaCalls.Length;

        Task<int> waiting;
        using (new FileStream(rig.Sandbox.Inside(parent, Rid + ".install.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
        {
            waiting = rig.StartAsync(TextWriter.Null, "--out", "waited");
            while (!waiting.IsCompleted && rig.JavaCalls.Length < java + 1) await Task.Delay(20);
            foreach (var (path, text) in current) File.WriteAllText(path, text);
        }

        Assert.Equal(1, await waiting);
        Assert.DoesNotContain(rig.JavaCalls[java..], call => call.Contains("tla2sany.SANY", StringComparison.Ordinal));
        foreach (var (path, text) in current) Assert.Equal(text, File.ReadAllText(path));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("a managed runtime that lost its execute bit is not ready, and is planned for repair and left in place")]
    [UnsupportedOSPlatform("windows")]
    [Trait("Job", "trap: a managed runtime that lost its execute bit is not ready, and is planned for repair and left in place")]
    public async Task AManagedRuntimeThatCannotExecute_IsPlannedForRepair_AndLeftInPlace()
    {
        using var rig = new StatechartReadyRig(fixture);
        await rig.InstallAsync();
        var java = rig.Sandbox.Inside(rig.Managed.Read().Java!);
        File.SetUnixFileMode(java, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        var store = rig.Sandbox.Snapshot(rig.Managed.Root);
        using var output = new StringWriter();

        Assert.Equal(3, await rig.StartAsync(output, "--out", "repair"));

        var plan = JsonNode.Parse(output.ToString())!.AsObject();
        Assert.Equal(["java"], plan["repair"]!.AsArray().Select(name => name!.GetValue<string>()));
        Assert.Equal(store, rig.Sandbox.Snapshot(rig.Managed.Root));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(java));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("crash-left install stages and receipt temp files are swept under the install lock")]
    [Trait("Job", "trap: DYD-415 crash-left install stages and receipt temp files are swept under the install lock")]
    public async Task AnInstall_SweepsTheStagesAndReceiptTempFilesACrashLeft()
    {
        using var rig = new StatechartReadyRig(fixture);
        var request = await rig.PlanAsync();
        var parent = Path.GetDirectoryName(rig.Managed.Root)!;
        var stage = Directory.CreateDirectory(rig.Sandbox.Inside(parent, ".install-" + Rid + "-crashed", "node")).Parent!.FullName;
        var receipt = rig.Sandbox.Inside(parent, ".receipt-" + Rid + "-crashed");
        File.WriteAllText(receipt, "{}");
        var other = Path.Combine(parent, ".receipt-win-x64-crashed");
        File.WriteAllText(other, "{}");

        Assert.Equal(1, await rig.ResumeAsync(request));

        Assert.False(Directory.Exists(stage));
        Assert.False(File.Exists(receipt));
        Assert.True(File.Exists(other));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 Clarification on Linux TLC runs only through the payload's sealed loopback bootstrap, never as raw TLC")]
    [Trait("Job", "contract: DR 062 Clarification on Linux TLC runs only through the payload's sealed loopback bootstrap, never as raw TLC")]
    public async Task TlcRunsOnlyThroughTheSealedLoopbackBootstrap()
    {
        using var rig = new StatechartReadyRig(fixture);

        await rig.InstallAsync();

        var tlc = Assert.Single(rig.JavaCalls, call => call.Contains("-workers", StringComparison.Ordinal));
        Assert.Contains("skills/engineering/statechart/scripts/java/statechart-tlc-bootstrap.jar:", tlc);
        Assert.Contains(" dydo.statechart.LoopbackTlc ", tlc);
        Assert.DoesNotContain("tlc2.TLC", tlc);
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("a runtime that does not answer the exact ready frame must never be released (DR 062 §6 startup gates)")]
    [Trait("Job", "trap: a runtime that does not answer the exact ready frame must never be released (DR 062 §6 startup gates)")]
    public async Task ARuntimeThatAnswersAnotherReadyFrame_IsNeverReleased_AndNothingIsPlaced()
    {
        using var rig = new StatechartReadyRig(fixture, ready: "ready:1:another-nonce");
        var request = await rig.PlanAsync();

        await Assert.ThrowsAsync<InvalidDataException>(() => rig.ResumeAsync(request));

        Assert.Single(rig.NodeCalls);
        Assert.Empty(rig.Releases);
        Assert.Equal(["node", "java", "tlc", "pele"], StatechartManaged.Missing(rig.Managed.Read()));
        Assert.Empty(rig.Runs);
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("an installed link whose followed path leaves the root must be rejected")]
    [Trait("Job", "trap: an installed link whose followed path leaves the root must be rejected")]
    public async Task AManagedComponentWhoseLinkLeavesIt_IsPlannedForRepair()
    {
        using var rig = new StatechartReadyRig(fixture);
        await rig.InstallAsync();
        var component = Path.Combine(rig.Managed.Root, "pele");
        File.WriteAllText(Path.Combine(rig.Managed.Root, "..", "outside"), "decoy");
        File.CreateSymbolicLink(Path.Combine(component, "content", "package", "escape"), "../../../../outside");
        var receipt = Path.Combine(component, ".ready.json");
        var identity = JsonNode.Parse(File.ReadAllText(receipt))!.AsObject();
        var files = identity["files"]!.AsArray().Select(row => row!.DeepClone())
            .Append(new JsonObject { ["path"] = "content/package/escape", ["link"] = "../../../../outside" })
            .OrderBy(row => row!["path"]!.GetValue<string>(), StringComparer.Ordinal).ToArray();
        identity["files"] = new JsonArray(files);
        File.WriteAllText(receipt, identity.ToJsonString());
        using var output = new StringWriter();

        Assert.Equal(3, await rig.StartAsync(output, "--out", "repair"));

        var plan = JsonNode.Parse(output.ToString())!.AsObject();
        Assert.Equal(["pele"], plan["repair"]!.AsArray().Select(name => name!.GetValue<string>()));
        Assert.True(File.Exists(Path.Combine(component, "content", "package", "escape")));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 Consequences installed content changed under a valid receipt is planned for repair and left in place until approved; the approved resume replaces only that component, verified")]
    [Trait("Job", "contract: DR 062 Consequences installed content changed under a valid receipt is planned for repair and left in place until approved; the approved resume replaces only that component, verified")]
    public async Task ChangedInstalledContent_IsRepairedOnlyOnApproval_AndOnlyThatComponent()
    {
        using var rig = new StatechartReadyRig(fixture);
        await rig.InstallAsync();
        var renderer = rig.Sandbox.Inside(rig.Managed.Read().Renderer!);
        File.WriteAllText(renderer, "export const render = () => 'changed';\n");
        var others = new[] { "node", "java", "tlc" }.ToDictionary(name => name, name => rig.Sandbox.Snapshot(Path.Combine(rig.Managed.Root, name)));
        var downloads = rig.Sandbox.Server.Requests.Count;
        using var output = new StringWriter();

        Assert.Equal(3, await rig.StartAsync(output, "--out", "repaired"));

        var plan = JsonNode.Parse(output.ToString())!.AsObject();
        Assert.Equal(["pele"], plan["repair"]!.AsArray().Select(name => name!.GetValue<string>()));
        Assert.Equal("export const render = () => 'changed';\n", File.ReadAllText(renderer));
        Assert.Equal(downloads, rig.Sandbox.Server.Requests.Count);

        Assert.Equal(1, await rig.ResumeAsync(plan["request"]!.GetValue<string>()));

        Assert.Equal(["GET /pele/pele.tgz"], rig.Sandbox.Server.Requests.Skip(downloads));
        Assert.Equal("export const render = () => '';\n", File.ReadAllText(rig.Managed.Read().Renderer!));
        foreach (var (name, snapshot) in others) Assert.Equal(snapshot, rig.Sandbox.Snapshot(Path.Combine(rig.Managed.Root, name)));
        Assert.Equal(plan["request"]!.GetValue<string>(), rig.Runs[^1].Continues);
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("dydo-commands-utilities.md resume + DR 062 §5 inputs that change while the resume installs stop it before the chart continues: no checker starts and the request is kept")]
    [Trait("Job", "contract: dydo-commands-utilities.md resume + DR 062 §5 inputs that change while the resume installs stop it before the chart continues: no checker starts and the request is kept")]
    public async Task InputsChangedWhileTheResumeInstalls_StopItBeforeTheChartContinues()
    {
        using var rig = new StatechartReadyRig(fixture, during: "echo '\\* changed while installing' >> {spec}");
        var request = await rig.PlanAsync();

        var error = await Assert.ThrowsAsync<IOException>(() => rig.ResumeAsync(request));

        Assert.Contains("fresh", error.Message);
        Assert.NotEmpty(rig.Releases);
        Assert.Empty(rig.Runs);
        Assert.True(File.Exists(request));
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(request)!, "completed.json")));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("an extraction a crash left behind is swept by the next run")]
    [Trait("Job", "trap: DYD-415 an extraction a crash left behind is swept by the next run")]
    public async Task AnExtractionACrashLeftBehind_IsSweptByTheNextRun()
    {
        using var rig = new StatechartReadyRig(fixture);
        var stale = Directory.CreateDirectory(rig.Sandbox.Inside(rig.Sandbox.ManagedRoot("assets"), rig.Assets.Release, ".extract-crashed")).FullName;
        File.WriteAllText(Path.Combine(stale, "partial"), "interrupted");

        await rig.PlanAsync();

        Assert.False(Directory.Exists(stale));
    }
}
