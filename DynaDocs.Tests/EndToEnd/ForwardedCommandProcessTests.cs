namespace DynaDocs.Tests.EndToEnd;

using System.CommandLine;
using System.Diagnostics;
using DynaDocs.Commands;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// A command line with another word before the command reaches the command tree instead of the handling Program.cs
/// gives it. Every name the tree does not run is tried that way through the built CLI: each
/// <see cref="ForwardedCommand"/>, and any name left without an action. They are read from the tree, so one added
/// later is tried too. <see cref="OwnNameProcessTests"/> holds a second <c>dydo</c>, which no command sees.
/// </summary>
[Collection("EndToEnd")]
public sealed class ForwardedCommandProcessTests(EndToEndFixture fixture) : IDisposable
{
    private readonly HostIsolation _host = new(FixtureRoot.Path);
    private readonly string _folder = FixtureRoot.CreateFolder("dydo-e2e-forwarded-");

    public void Dispose()
    {
        try { Directory.Delete(_folder, true); }
        catch (IOException) { /* a temp directory another process still holds is left for the OS */ }
        _host.Dispose();
    }

    public static TheoryData<string> Names => [.. Below(DydoRootCommand.Create(), "")];

    private static IEnumerable<string> Below(Command command, string above) => command.Subcommands.SelectMany(sub =>
    {
        var spelled = $"{above} {sub.Name}".TrimStart();
        IEnumerable<string> own = sub is ForwardedCommand || sub.Action == null ? [spelled] : [];
        return own.Concat(Below(sub, spelled));
    });

    private static Command Find(string spelled) =>
        spelled.Split(' ').Aggregate((Command)DydoRootCommand.Create(), (above, name) => above.Subcommands.Single(sub => sub.Name == name));

    [Theory]
    [MemberData(nameof(Names))]
    [Trait("Job", "trap: DYD-4609 and DYD-4616, a code-check or statechart call with another word before it reached the command tree, ran nothing and exited with a verdict's code")]
    public void ANameTheTreeDoesNotRun_IsNeverAVerdict(string spelled)
    {
        var words = spelled.Split(' ');
        var command = Find(spelled);
        string[] required = [.. command.Options.Where(option => option.Required).SelectMany(option => new[] { option.Name, "x" })];
        List<string[]> ways =
        [
            ["run", .. words, .. required],
            ["run", .. words, .. required, "extra"],
            ["run", .. words],
        ];
        // Program.cs hands these names' --help to the program they start, so the tree's help must not answer it.
        if (CodeCheckCommand.IsInvocation(words) || TestCommand.IsInvocation(words))
            ways.AddRange([["run", .. words, "--help"], ["run", .. words, "/?"]]);
        // This one starts with the name, but Program.cs reads --help as the value of --out.
        if (spelled == "statechart")
            ways.Add(["statechart", "--out", "--help"]);

        Assert.All(ways, way =>
        {
            var (code, stdout, stderr) = Run(way);

            var said = $"dydo {string.Join(' ', way)}: exit {code}\nstdout: {stdout}\nstderr: {stderr}";
            // A group with no action of its own is refused by the tree itself, which asks for a subcommand.
            if (command is ForwardedCommand)
                Assert.True(code == 2 && stdout.Length == 0 && stderr.Trim() == $"dydo {spelled}: nothing ran. dydo could not read the call.", said);
            else
                Assert.True(code != 0 && stderr.Length > 0, said);
        });
    }

    private (int Code, string Stdout, string Stderr) Run(string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = _folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var (name, value) in _host.Variables)
            if (value == null) start.Environment.Remove(name);
            else start.Environment[name] = value;
        start.ArgumentList.Add(fixture.DllPath);
        foreach (var argument in arguments) start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        Assert.True(process.WaitForExit(120_000), $"dydo {string.Join(' ', arguments)} did not exit within 120 s");
        return (process.ExitCode, stdout.Result, stderr.Result);
    }
}
