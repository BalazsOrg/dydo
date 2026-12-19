namespace DynaDocs.Tests.Statechart;

using System.ComponentModel;
using System.Diagnostics;
using DynaDocs.Services.Statechart;
using DynaDocs.Tests.EndToEnd;
using static StatechartRows;

/// <summary>
/// The POSIX run's own launch, up to its exec handoff, in a <see cref="StatechartReadyRig"/>. A run that
/// succeeds replaces this process with the checking runtime, so these rows give it a runtime that cannot
/// exec, or a cancelled token: the handoff's error, or the cancellation, comes back here, and the owner
/// still drains and cleans. Expected values come from DR 062 §5-§6. The confinement row shows every
/// owner's scratch inside the row's own temp folder (DYD-1781).
/// </summary>
[Collection("StatechartProcess")]
public sealed class StatechartHandoffTests(EndToEndFixture fixture)
{
    [Fact]
    [Trait("Job", "contract: DR 062 §5 §6 a run whose checking runtime cannot exec reaches the handoff, surfaces its error, publishes nothing, and its owner cleans the scratch")]
    public async Task ARunWhoseRuntimeCannotExec_SurfacesTheHandoffError_AndTheOwnerCleansUp()
    {
        using var rig = new StatechartReadyRig(fixture);

        var error = await Assert.ThrowsAsync<Win32Exception>(() => RunAsync(rig, CancellationToken.None));

        Assert.Contains("exec handoff", error.Message);
        AssertNothingLeft(rig);
    }

    [Fact]
    [Trait("Job", "contract: DR 062 §5 §6 a cancelled run never hands off, publishes nothing, and its owner cleans the scratch")]
    public async Task ACancelledRun_NeverHandsOff_AndTheOwnerCleansUp()
    {
        using var rig = new StatechartReadyRig(fixture);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => RunAsync(rig, new CancellationToken(canceled: true)));

        AssertNothingLeft(rig);
    }

    [Fact]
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
    [Trait("Job", "trap: DYD-1781 a temp folder too long for a socket sends dydo's control sockets to the shared /tmp/dydo-statechart-UID")]
    public void ATempFolderTooLongForASocket_IsRefusedBeforeAnythingStarts()
    {
        var fits = "/" + new string('t', 107 - "/CoreFxPipe_statechart-".Length - 32 - 1);

        StatechartSandbox.RequireSocketFits(fits);
        Assert.Throws<InvalidOperationException>(() => StatechartSandbox.RequireSocketFits(fits + "t"));
    }

    // Inside an ordinary row: a folder named with a colon, a link to it, and a plain folder beside them.
    [Fact]
    [Trait("Job", "trap: DYD-1781 a row folder whose path, direct or through a link, holds a colon splits the sandbox PATH, so dydo finds a sibling's runtime")]
    public void AFolderWhosePathHoldsAColon_IsRefused_DirectOrThroughALink()
    {
        using var outer = new StatechartSandbox(fixture.DllPath);
        var colon = Directory.CreateDirectory(Path.Combine(outer.Root, "tools:tmp")).FullName;
        var linked = Directory.CreateSymbolicLink(Path.Combine(outer.Root, "linked"), colon).FullName;
        var plain = Directory.CreateDirectory(Path.Combine(outer.Root, "plain")).FullName;

        StatechartSandbox.RequireSinglePathEntry(plain);
        Assert.Throws<InvalidOperationException>(() => StatechartSandbox.RequireSinglePathEntry(colon));
        var error = Assert.Throws<InvalidOperationException>(() => StatechartSandbox.RequireSinglePathEntry(Path.Combine(linked, "below")));
        Assert.Contains(colon, error.Message);
    }

    // The sandbox is refused before it allocates its folder, starts its fake server or launches anything.
    [Theory]
    [InlineData("a temp folder named with a colon")]
    [InlineData("a link to a temp folder named with a colon")]
    [Trait("Job", "trap: DYD-1781 a sandbox over a temp folder whose real path holds a colon is refused before it allocates, listens or launches")]
    public void ASandboxOverAColonTempFolder_IsRefusedBeforeItAllocatesAnything(string temp)
    {
        using var outer = new StatechartSandbox(fixture.DllPath);
        var colon = Directory.CreateDirectory(Path.Combine(outer.Root, "tools:tmp")).FullName;
        var ambient = temp.StartsWith("a link", StringComparison.Ordinal)
            ? Directory.CreateSymbolicLink(Path.Combine(outer.Root, "linked"), colon).FullName : colon;
        var saved = Environment.GetEnvironmentVariable("TMPDIR");
        Environment.SetEnvironmentVariable("TMPDIR", ambient);
        try
        {
            Assert.Throws<InvalidOperationException>(() =>
            {
                using (new StatechartSandbox(fixture.DllPath)) { }
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable("TMPDIR", saved);
        }

        Assert.Empty(Directory.EnumerateFileSystemEntries(colon));
    }

    // The real POSIX run with a model in the row's project and a runtime that does not exist.
    private static async Task<int> RunAsync(StatechartReadyRig rig, CancellationToken token)
    {
        var request = StatechartRequest.Capture([Spec], rig.Sandbox.Project, rig.Assets, Rid);
        var payload = await rig.Assets.ExtractAsync(rig.Home.Assets, CancellationToken.None);
        // By the run, the flow's resolver has always made the state root the owner journals in.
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
            // The handoff enters the caller's folder before its exec; a failed exec leaves this process there.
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
