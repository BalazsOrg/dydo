namespace DynaDocs.Tests.Statechart;

using System.ComponentModel;
using System.Diagnostics;
using DynaDocs.Services.Statechart;
using DynaDocs.Tests.EndToEnd;
using Dytest.TestTags;
using static StatechartRows;

[Collection("StatechartProcess")]
public sealed class StatechartHandoffTests(EndToEndFixture fixture)
{
    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §5 §6 a run whose checking runtime cannot exec reaches the handoff, surfaces its error, publishes nothing, and its owner cleans the scratch")]
    [Trait("Job", "contract: DR 062 §5 §6 a run whose checking runtime cannot exec reaches the handoff, surfaces its error, publishes nothing, and its owner cleans the scratch")]
    public async Task ARunWhoseRuntimeCannotExec_SurfacesTheHandoffError_AndTheOwnerCleansUp()
    {
        using var rig = new StatechartReadyRig(fixture);

        var error = await Assert.ThrowsAsync<Win32Exception>(() => RunAsync(rig, CancellationToken.None));

        Assert.Contains("exec handoff", error.Message);
        AssertNothingLeft(rig);
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Contract("DR 062 §5 §6 a cancelled run never hands off, publishes nothing, and its owner cleans the scratch")]
    [Trait("Job", "contract: DR 062 §5 §6 a cancelled run never hands off, publishes nothing, and its owner cleans the scratch")]
    public async Task ACancelledRun_NeverHandsOff_AndTheOwnerCleansUp()
    {
        using var rig = new StatechartReadyRig(fixture);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(rig, new CancellationToken(canceled: true)));

        AssertNothingLeft(rig);
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("a fixture that leaves this process's temp folder ambient lets the owner's scratch and sockets land outside the row")]
    [Trait("Job", "trap: DYD-1781 a fixture that leaves this process's temp folder ambient lets the owner's scratch and sockets land outside the row")]
    public async Task EveryOwnersScratch_LiesInTheRowsTempFolder()
    {
        using var rig = new StatechartReadyRig(fixture);

        await rig.InstallAsync();

        Assert.NotEmpty(rig.NodeTemps);
        Assert.All(rig.NodeTemps, temp => Assert.StartsWith(rig.Sandbox.Temp + "/.statechart-", temp));
        Assert.Empty(Directory.GetDirectories(rig.Sandbox.Temp, ".statechart-*"));
        Assert.Empty(Directory.GetFiles(rig.Sandbox.Temp, "CoreFxPipe_*"));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("a temp folder too long for a socket sends dydo's control sockets to the shared /tmp/dydo-statechart-UID")]
    [Trait("Job", "trap: DYD-1781 a temp folder too long for a socket sends dydo's control sockets to the shared /tmp/dydo-statechart-UID")]
    public void ATempFolderTooLongForASocket_IsRefusedBeforeAnythingStarts()
    {
        var fits = "/" + new string('t', 107 - "/CoreFxPipe_statechart-".Length - 32 - 1);

        StatechartSandbox.RequireSocketFits(fits);
        Assert.Throws<InvalidOperationException>(() => StatechartSandbox.RequireSocketFits(fits + "t"));
    }

    [Fact]
    [Feature("dydo.statechart"), EndToEndTest, Trap("a row folder whose path, direct or through a link, holds a colon splits the sandbox PATH, so dydo finds a sibling's runtime")]
    [Trait("Job", "trap: DYD-1781 a row folder whose path, direct or through a link, holds a colon splits the sandbox PATH, so dydo finds a sibling's runtime")]
    public void AFolderWhosePathHoldsAColon_IsRefused_DirectOrThroughALink()
    {
        using var outer = new StatechartSandbox(fixture.DllPath);
        var colon = Directory.CreateDirectory(Path.Combine(outer.Root, "tools:tmp")).FullName;
        var child = Directory.CreateDirectory(Path.Combine(colon, "child")).FullName;
        var linked = Directory.CreateSymbolicLink(Path.Combine(outer.Root, "linked"), child).FullName;
        var plain = Directory.CreateDirectory(Path.Combine(outer.Root, "plain")).FullName;

        StatechartSandbox.RequireSinglePathEntry(plain);
        Assert.Throws<InvalidOperationException>(() => StatechartSandbox.RequireSinglePathEntry(colon));
        var error = Assert.Throws<InvalidOperationException>(() => StatechartSandbox.RequireSinglePathEntry(Path.Combine(linked, "below")));
        Assert.Contains(colon, error.Message);
        Assert.Throws<InvalidOperationException>(() => StatechartSandbox.RequireSinglePathEntry(Path.Combine(linked, "..", "bin")));
    }

    [Theory]
    [Feature("dydo.statechart"), EndToEndTest, Trap("a sandbox over a temp folder whose real path holds a colon is refused, leaves that folder empty and runs no sibling's runtime")]
    [InlineData(false)]
    [InlineData(true)]
    [Trait("Job", "trap: DYD-1781 a sandbox over a temp folder whose real path holds a colon is refused, leaves that folder empty and runs no sibling's runtime")]
    public void ASandboxOverAColonTempFolder_IsRefused_AndLeavesNothingThere(bool throughLink)
    {
        using var outer = new StatechartSandbox(fixture.DllPath);
        var decoy = Path.Combine(outer.Root, "tools");
        StatechartStandInRuntimes.WriteNode(decoy);
        var colon = Directory.CreateDirectory(Path.Combine(outer.Root, "tools:tmp")).FullName;
        var ambient = throughLink
            ? Directory.CreateSymbolicLink(Path.Combine(outer.Root, "linked"), colon).FullName : colon;
        var saved = Environment.GetEnvironmentVariable("TMPDIR");
        Environment.SetEnvironmentVariable("TMPDIR", ambient);
        try
        {
            var error = Assert.Throws<InvalidOperationException>(() =>
            {
                using (new StatechartSandbox(fixture.DllPath)) { }
            });
            Assert.Contains(colon, error.Message);
            Assert.Contains("PATH", error.Message);
        }
        finally
        {
            Environment.SetEnvironmentVariable("TMPDIR", saved);
        }

        Assert.Empty(Directory.EnumerateFileSystemEntries(colon));
        Assert.Empty(StatechartStandInRuntimes.Calls(decoy, "node"));
    }

    private static async Task<int> RunAsync(StatechartReadyRig rig, CancellationToken token)
    {
        var request = StatechartRequest.Capture([Spec], rig.Sandbox.Project, rig.Assets, Rid);
        var payload = await rig.Assets.ExtractAsync(rig.Home.Assets, CancellationToken.None);
        Directory.CreateDirectory(rig.Home.State);
        var missing = Path.Combine(rig.Sandbox.Root, "missing-runtime");
        var dependencies = new StatechartDependencies(missing, missing, missing, missing);
        var cwd = Environment.CurrentDirectory;
        try
        {
            return await PosixStatechartRun.RunAsync(request, dependencies, payload, rig.Home, null, new ProcessStartInfo(rig.Dydo), token);
        }
        finally
        {
            Environment.CurrentDirectory = cwd;
        }
    }

    private static void AssertNothingLeft(StatechartReadyRig rig)
    {
        Assert.Empty(Directory.GetDirectories(rig.Sandbox.Project, ".statechart-*"));
        Assert.Empty(Directory.GetDirectories(rig.Sandbox.Temp, ".statechart-*"));
        Assert.False(Directory.Exists(Path.Combine(rig.Sandbox.Project, "spaced model-chart")));
    }
}
