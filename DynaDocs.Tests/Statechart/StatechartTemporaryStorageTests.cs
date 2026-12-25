namespace DynaDocs.Tests.Statechart;

using System.Runtime.Versioning;

[SupportedOSPlatform("linux")]
[Trait("Job", "trap: a TMPDIR statechart cannot use failed without a true cause or a remedy, and left a folder behind (DYD-897, DYD-4633, DYD-4634)")]
public class StatechartTemporaryStorageTests
{
    // A short TMPDIR also holds the owner's socket; a long one sends the socket to /tmp and fails only at the scratch.
    [SkippableTheory]
    [InlineData("denied", 6, "Permission denied")]
    [InlineData("denied", 80, "Permission denied")]
    [InlineData("missing", 6, "No such file or directory")]
    [InlineData("missing", 80, "No such file or directory")]
    [InlineData("a file", 6, "Not a directory")]
    [InlineData("a file", 80, "Not a directory")]
    [InlineData("a link", 6, "there is a link in its path")]
    [InlineData("a link", 80, "there is a link in its path")]
    [InlineData("relative", 6, "it is not an absolute path")]
    public async Task AnUnusableTempDir_IsNamedWithItsCauseAndRemedy_AndLeavesNoFolder(string kind, int length, string cause)
    {
        Skip.IfNot(OperatingSystem.IsLinux(), "POSIX ownership runs on Linux.");
        Skip.If(kind == "denied" && Environment.IsPrivilegedProcess, "Root writes past a directory's mode.");
        using var scope = new StatechartTestDirectory();
        File.WriteAllText(Path.Combine(scope.Path, "model.tla"), "---- MODULE model ----\n====\n");
        File.WriteAllText(Path.Combine(scope.Path, "model.cfg"), "\n");
        var state = Path.Combine(scope.Path, "state");
        var foreign = Directory.CreateDirectory(Path.Combine(state, ".statechart-of-another-run")).FullName;
        var target = Directory.CreateDirectory(Path.Combine(scope.Path, "target")).FullName;
        var name = new string('d', length);
        var temp = kind == "relative" ? name : Path.Combine(scope.Path, name);
        switch (kind)
        {
            case "denied": Directory.CreateDirectory(temp, UnixFileMode.UserRead | UnixFileMode.UserExecute); break;
            case "a file": File.WriteAllText(temp, ""); break;
            case "a link": Directory.CreateSymbolicLink(temp, target); break;
            case "relative": Directory.CreateDirectory(Path.Combine(scope.Path, name)); break;
        }
        var start = StatechartOfflineProcess.Start(scope.Path, "", ["statechart", "model.tla"]);
        start.Environment["TMPDIR"] = temp;
        var (exit, output, error) = await StatechartOfflineProcess.Run(start);
        Assert.True(exit == 2, $"exit {exit}, expected 2: {error}");
        Assert.Equal("", output);
        Assert.Contains($"Cannot use the temporary directory {temp}: {cause}. " +
            "Set TMPDIR to the absolute path of an existing directory you can write to, with no link in it.", error);
        if (length == 80)
            Assert.Contains("Could not create the working folders. Any cause is in the lines above.", error);
        Assert.Empty(Directory.GetDirectories(target));
        Assert.Equal([foreign], StatechartLeftovers.Left(state));
    }
}
