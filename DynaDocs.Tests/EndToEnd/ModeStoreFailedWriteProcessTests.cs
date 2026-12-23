namespace DynaDocs.Tests.EndToEnd;

using System.Diagnostics;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// <c>dydo mode set</c> through the built CLI when the write itself fails, as on a full disk. The child
/// runs under a zero file-size limit with SIGXFSZ ignored: files still open, are created and truncate,
/// and the first byte written to one fails with EFBIG. HOME and XDG_DATA_HOME are scratch, so the store
/// is too. The limit is POSIX; Windows promises no more here than File.Move's documented replacement.
/// </summary>
[Collection("EndToEnd")]
public sealed class ModeStoreFailedWriteProcessTests(EndToEndFixture fixture) : IDisposable
{
    private readonly HostIsolation _host = new(FixtureRoot.Path);

    private string DataHome => Path.Combine(_host.Scratch, "data");

    private string Store => Path.Combine(DataHome, "dydo", "mode.json");

    public void Dispose() => _host.Dispose();

    [Fact]
    [Trait("Job", "trap: DYD-893 a mode set whose write failed after the store was truncated left it empty and lost an ON; it must fail with exit 2 and one error naming the store, and keep the previous value")]
    public void Set_WhoseWriteFails_KeepsThePreviousValue()
    {
        if (OperatingSystem.IsWindows())
            return; // no file-size limit to fail the write with
        Assert.Equal((0, "overnight: on\n", ""), Run("", "set", "overnight", "on"));
        var before = File.ReadAllBytes(Store);

        // .NET maps its own code through a sized file unless W^X is off, and could not start under the limit.
        var (code, stdout, stderr) = Run("trap '' XFSZ; ulimit -c 0; ulimit -f 0; export DOTNET_EnableWriteXorExecute=0; ", "set", "overnight", "off");

        Assert.True(before.AsSpan().SequenceEqual(File.ReadAllBytes(Store)),
            $"the store changed from {before.Length} to {new FileInfo(Store).Length} bytes; exit {code}\n{stdout}{stderr}");
        Assert.True(code == 2, $"exit {code}, expected 2\n{stdout}{stderr}");
        Assert.Equal("", stdout);
        Assert.StartsWith($"Cannot write the mode store {Store}: ", Assert.Single(stderr.TrimEnd('\n').Split('\n')));
        Assert.Equal([Store], Directory.GetFileSystemEntries(Path.GetDirectoryName(Store)!));
        Assert.Equal((0, "overnight: on\n", ""), Run("", "show"));
    }

    private (int Code, string Stdout, string Stderr) Run(string limits, params string[] mode)
    {
        var start = new ProcessStartInfo("/bin/sh")
        {
            WorkingDirectory = _host.Scratch,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var (name, value) in _host.Variables)
            if (value == null) start.Environment.Remove(name);
            else start.Environment[name] = value;
        start.Environment["XDG_DATA_HOME"] = Directory.CreateDirectory(DataHome).FullName;
        start.Environment["DOTNET_EnableDiagnostics"] = "0";
        foreach (var argument in new[] { "-c", limits + "exec dotnet \"$0\" mode \"$@\"", fixture.DllPath }.Concat(mode))
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        process.WaitForExit();
        return (process.ExitCode, stdout.Result, stderr.Result);
    }
}
