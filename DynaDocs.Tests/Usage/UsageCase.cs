namespace DynaDocs.Tests.Usage;

using System.Text.Json;
using DynaDocs.Commands;
using DynaDocs.Services.Usage;
using DynaDocs.Tests.Integration.GuardHook;

/// <summary>
/// One <c>dydo usage</c> case: a fake proxy, a fake key file in scratch and a clock stopped at
/// 2026-12-23 12:00 UTC. The command's real port and key file are never read: every run is given these.
/// </summary>
internal sealed class UsageCase : IDisposable
{
    public const string Key = "fake-management-key-for-tests";

    private readonly string _scratch = FixtureRoot.CreateFolder("dydo-usage-");

    public UsageCase()
    {
        KeyFile = Path.Combine(_scratch, "management.key");
        File.WriteAllText(KeyFile, Key + "\n");
    }

    public FakeUsageProxy Proxy { get; } = new();

    public string KeyFile { get; }

    public int? Port { get; set; }

    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);

    public (int Code, string Stdout, string Stderr) Run(params string[] arguments)
    {
        var command = UsageCommand.Create(new UsageSource(Port ?? Proxy.Port, KeyFile, Timeout), new StoppedClock());
        return ConsoleCapture.All(() => command.Parse(arguments).Invoke());
    }

    public JsonElement Json(int code = 0)
    {
        var run = Run("--json");
        Assert.True(run.Code == code, $"exit {run.Code}, expected {code}: {run.Stdout}{run.Stderr}");
        using var document = JsonDocument.Parse(run.Stdout);
        return document.RootElement.Clone();
    }

    /// <summary>The one printed line that starts with this account or provider.</summary>
    public string Line(string start)
    {
        var (code, stdout, stderr) = Run();
        Assert.True(code == 0, $"exit {code}, expected 0: {stdout}{stderr}");
        return Assert.Single(stdout.Split('\n', StringSplitOptions.TrimEntries), line => line.StartsWith(start, StringComparison.Ordinal));
    }

    public static string Claude(double weeklyUsed, string weeklyReset, double shortUsed = 10) =>
        $$$"""{"five_hour":{"utilization":{{{shortUsed}}},"resets_at":"2026-12-23T15:00:00+00:00"},"seven_day":{"utilization":{{{weeklyUsed}}},"resets_at":"{{{weeklyReset}}}"}}""";

    /// <summary>A Codex answer with one weekly window; <paramref name="reset"/> is raw JSON.</summary>
    public static string Codex(int used, string reset) =>
        $$$"""{"rate_limit":{"primary_window":{"used_percent":{{{used}}},"limit_window_seconds":604800,"reset_at":{{{reset}}}},"secondary_window":null}}""";

    public void Dispose()
    {
        Proxy.Dispose();
        Directory.Delete(_scratch, recursive: true);
    }

    private sealed class StoppedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
    }
}
