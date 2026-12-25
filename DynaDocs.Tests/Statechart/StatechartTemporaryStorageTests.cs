namespace DynaDocs.Tests.Statechart;

using System.Runtime.Versioning;

[SupportedOSPlatform("linux")]
[Trait("Job", "trap: a TMPDIR the user cannot write failed without naming the directory or a remedy (DYD-897)")]
public class StatechartTemporaryStorageTests
{
    // A short TMPDIR also holds the owner's socket; a long one sends the socket to /tmp and fails only at the scratch.
    [SkippableTheory]
    [InlineData(6)]
    [InlineData(80)]
    public async Task ADeniedTempDir_IsNamedWithItsRemedy(int length)
    {
        Skip.IfNot(OperatingSystem.IsLinux(), "POSIX ownership runs on Linux.");
        Skip.If(Environment.IsPrivilegedProcess, "Root writes past a directory's mode.");
        using var scope = new StatechartTestDirectory();
        File.WriteAllText(Path.Combine(scope.Path, "model.tla"), "---- MODULE model ----\n====\n");
        File.WriteAllText(Path.Combine(scope.Path, "model.cfg"), "\n");
        var denied = Directory.CreateDirectory(Path.Combine(scope.Path, new string('d', length))).FullName;
        File.SetUnixFileMode(denied, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        var start = StatechartOfflineProcess.Start(scope.Path, "", ["statechart", "model.tla"]);
        start.Environment["TMPDIR"] = denied;
        var (exit, output, error) = await StatechartOfflineProcess.Run(start);
        Assert.True(exit == 2, $"exit {exit}, expected 2: {error}");
        Assert.Equal("", output);
        Assert.Contains($"temporary directory {denied}: Permission denied. Set TMPDIR to a directory you can write to.", error);
    }
}
