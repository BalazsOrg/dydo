namespace DynaDocs.Tests.Statechart;

using System.Runtime.Versioning;
using DynaDocs.Tests.EndToEnd;
using static StatechartRows;

/// <summary>
/// A TMPDIR statechart cannot use, through the built CLI in a <see cref="StatechartSandbox"/>. Each is short enough for the
/// owner's control socket, so it fails there. A longer one sends the socket to a folder outside every sandbox and fails only at
/// the scratch, which <see cref="StatechartPosixOwnerTests"/> drives at the owner.
/// </summary>
[Collection("EndToEnd")]
[Trait("Job", "trap: a TMPDIR statechart cannot use failed without a true cause or a remedy, and left a folder behind (DYD-897, DYD-4633, DYD-4634)")]
public sealed class StatechartTemporaryStorageTests : IDisposable
{
    private readonly StatechartSandbox _sandbox;

    public StatechartTemporaryStorageTests(EndToEndFixture fixture)
    {
        _sandbox = new StatechartSandbox(fixture.DllPath);
        Model(_sandbox);
    }

    public void Dispose() => _sandbox.Dispose();

    [SkippableTheory]
    [InlineData("denied", "Permission denied")]
    [InlineData("missing", "No such file or directory")]
    [InlineData("a file", "Not a directory")]
    [InlineData("a link", "there is a link in its path")]
    [InlineData("relative", "it is not an absolute path")]
    [UnsupportedOSPlatform("windows")]
    public void AnUnusableTempDir_IsNamedWithItsCauseAndRemedy_AndLeavesNoFolder(string kind, string cause)
    {
        Skip.If(kind == "denied" && Environment.IsPrivilegedProcess, "Root writes past a directory's mode.");
        var foreign = Directory.CreateDirectory(Path.Combine(_sandbox.ManagedRoot("state"), ".statechart-of-another-run")).FullName;
        var target = Directory.CreateDirectory(Path.Combine(_sandbox.Root, "target")).FullName;
        var temp = StatechartBadFolder.Make(kind, _sandbox.Root, target);
        if (kind == "relative")
            Directory.CreateDirectory(Path.Combine(_sandbox.Project, temp));

        var result = _sandbox.Run([Spec], extra: new Dictionary<string, string> { ["TMPDIR"] = temp });

        Assert.True(result.ExitCode == 2, Describe(result));
        Assert.Equal("", result.Stdout);
        Assert.Contains($"Cannot use the temporary directory {temp}: {cause}. {StatechartBadFolder.Remedy}", result.Stderr);
        Assert.Empty(Directory.GetDirectories(target));
        Assert.Equal([foreign], StatechartLeftovers.Left(_sandbox.ManagedRoot("state")));
    }
}
