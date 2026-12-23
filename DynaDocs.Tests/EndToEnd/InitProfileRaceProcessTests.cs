namespace DynaDocs.Tests.EndToEnd;

using System.Diagnostics;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// Many <c>dydo init</c> processes at once, each in its own project, sharing one scratch <c>HOME</c>
/// and its <c>.bashrc</c>. The profile is large, so reading it for the marker takes long enough that
/// the processes overlap between the read and the append on every run, not on a lucky one.
/// </summary>
[Collection("EndToEnd")]
public sealed class InitProfileRaceProcessTests(EndToEndFixture fixture) : IDisposable
{
    private const int Processes = 12;
    private const string Block = "\n# dydo shell completions\neval \"$(dydo completions bash)\"\n";

    private readonly HostIsolation _host = new(FixtureRoot.Path);

    public void Dispose() => _host.Dispose();

    [Theory]
    [InlineData(true, true, Block)]
    [InlineData(false, true, "")]
    [InlineData(true, false, Block)]
    [InlineData(false, false, Block)]
    [Trait("Job", "trap: DYD-1843 init checked the profile for its marker and then appended with no lock, so processes running at once each added a completion block; where file locks do nothing, as with .NET's switch that turns them off, init leaves a profile that exists alone, and still creates a missing one once")]
    public async Task ManyInitsAtOnce_AddOneCompletionBlock_OrNoneWithoutFileLocks(bool locks, bool profileExists, string added)
    {
        if (OperatingSystem.IsWindows())
            return; // there the profile is under the real UserProfile known folder, which no HOME moves
        var profile = Path.Combine(_host.Home, profileExists ? ".bashrc" : ".bash_profile");
        var original = profileExists ? new string('#', 20_000_000) + "\n" : "";
        if (profileExists)
            File.WriteAllText(profile, original);

        var results = await Task.WhenAll(Enumerable.Range(0, Processes).Select(index => InitAsync(index, locks)));

        Assert.All(results, result => Assert.True(result.ExitCode == 0, $"dydo init none exited {result.ExitCode}, expected 0\n{result.Output}"));
        var after = File.ReadAllText(profile);
        Assert.True(after.StartsWith(original, StringComparison.Ordinal), "the profile's own text changed");
        Assert.Equal(added, after[original.Length..]);
        Assert.Equal([profile], Directory.GetFiles(_host.Home, ".bash*"));
    }

    private async Task<(int ExitCode, string Output)> InitAsync(int index, bool locks)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Directory.CreateDirectory(Path.Combine(_host.Scratch, $"project-{index}")).FullName,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var (name, value) in _host.Variables)
            if (value == null) start.Environment.Remove(name);
            else start.Environment[name] = value;
        start.Environment["SHELL"] = "/bin/bash";
        start.Environment["DOTNET_SYSTEM_IO_DISABLEFILELOCKING"] = locks ? "0" : "1";
        foreach (var argument in new[] { fixture.DllPath, "init", "none" }) start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        process.StandardInput.Close();
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await stdout + await stderr);
    }
}
