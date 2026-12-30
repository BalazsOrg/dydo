namespace DynaDocs.Tests.Statechart;

using System.Text.Json.Nodes;
using DynaDocs.Services.Statechart;

internal static class StatechartRows
{
    public const string Spec = "spaced model.tla";

    public static readonly StatechartAssets Assets = new();

    public static string Rid => LockedRuntime(StatechartRuntime.Identifier);

    public static string LockedRuntime(string name) => name.StartsWith("linux-", StringComparison.Ordinal) &&
        Lock()["platforms"]!.AsArray().Any(row => row!["rid"]!.GetValue<string>() == name)
        ? name
        : throw new PlatformNotSupportedException($"The statechart rows need a Linux runtime the dependency lock names, not '{name}'.");

    public static void Model(StatechartSandbox sandbox)
    {
        File.WriteAllText(Path.Combine(sandbox.Project, Spec), "---- MODULE Model ----\nVARIABLE x\nInit == x = 0\nNext == x' = x\n====\n");
        File.WriteAllText(Path.Combine(sandbox.Project, "spaced model.cfg"), "INIT Init\nNEXT Next\n");
    }

    public static JsonObject Plan((int ExitCode, string Stdout, string Stderr) result)
    {
        Assert.True(result.ExitCode == 3, $"exit {result.ExitCode}\nstdout: {result.Stdout}\nstderr: {result.Stderr}");
        return JsonNode.Parse(result.Stdout)!.AsObject();
    }

    public static string Request(StatechartSandbox sandbox, params string[] options) =>
        sandbox.Inside(Plan(sandbox.Run([Spec, .. options]))["request"]!.GetValue<string>());

    public static string[] Missing(JsonObject plan) =>
        plan["missing"]!.AsArray().Select(item => item!["name"]!.GetValue<string>()).ToArray();

    public static string Store(StatechartSandbox sandbox) => Store(sandbox, Assets.LockDigest);

    public static string Store(StatechartSandbox sandbox, string lockDigest) => sandbox.Inside(sandbox.ManagedRoot("deps"), lockDigest, Rid);

    public static StatechartRequests Requests(StatechartSandbox sandbox) => new(Home(sandbox), Assets, Rid);

    public static StatechartHome Home(StatechartSandbox sandbox) =>
        new(sandbox.ManagedRoot("assets"), sandbox.ManagedRoot("deps"), sandbox.ManagedRoot("state"));

    public static string[] SavedRequests(StatechartSandbox sandbox)
    {
        var root = Path.Combine(sandbox.ManagedRoot("state"), "requests");
        return Directory.Exists(root) ? Directory.GetDirectories(root) : [];
    }

    public static IReadOnlyDictionary<string, (string Url, string Integrity)> Locked()
    {
        var lockText = Lock();
        var platform = lockText["platforms"]!.AsArray().Single(row => row!["rid"]!.GetValue<string>() == Rid)!;
        (string, string) Row(JsonNode row, string integrity) => (row["url"]!.GetValue<string>(), row[integrity]!.GetValue<string>());
        return new Dictionary<string, (string, string)>
        {
            ["node"] = Row(platform["node"]!, "sha256"),
            ["java"] = Row(platform["java"]!, "sha256"),
            ["tlc"] = Row(lockText["tlc"]!, "sha256"),
            ["pele"] = Row(lockText["pele"]!, "integrity")
        };
    }

    private static JsonNode Lock()
    {
        using var stream = typeof(StatechartAssets).Assembly.GetManifestResourceStream("Statechart/lock.json")!;
        return JsonNode.Parse(stream)!;
    }

    public static string InstallCommand(StatechartSandbox sandbox) => $"dydo statechart install-skill --root \"{sandbox.Project}\"";

    public static string Describe((int ExitCode, string Stdout, string Stderr) result) =>
        $"exit {result.ExitCode}\nstdout: {result.Stdout}\nstderr: {result.Stderr}";
}
