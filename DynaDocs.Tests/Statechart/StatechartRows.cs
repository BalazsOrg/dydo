namespace DynaDocs.Tests.Statechart;

using System.Text.Json.Nodes;
using DynaDocs.Services.Statechart;

/// <summary>
/// What the plan and resume rows share: a model in the sandbox project, the plan JSON a missing-prerequisites
/// run prints, and the request store's view of the sandbox. Linux only, like the sandbox.
/// </summary>
internal static class StatechartRows
{
    public const string Spec = "spaced model.tla";

    /// <summary>The embedded release's payload and lock, as the spawned dydo sees them.</summary>
    public static readonly StatechartAssets Assets = new();

    public static string Rid => StatechartRuntime.Identifier;

    /// <summary>Writes <see cref="Spec"/> and its default config into the sandbox project.</summary>
    public static void Model(StatechartSandbox sandbox)
    {
        File.WriteAllText(Path.Combine(sandbox.Project, Spec), "---- MODULE Model ----\nVARIABLE x\nInit == x = 0\nNext == x' = x\n====\n");
        File.WriteAllText(Path.Combine(sandbox.Project, "spaced model.cfg"), "INIT Init\nNEXT Next\n");
    }

    /// <summary>The plan an exit-3 run printed; fails the row with dydo's output when there is none.</summary>
    public static JsonObject Plan((int ExitCode, string Stdout, string Stderr) result)
    {
        Assert.True(result.ExitCode == 3, $"exit {result.ExitCode}\nstdout: {result.Stdout}\nstderr: {result.Stderr}");
        return JsonNode.Parse(result.Stdout)!.AsObject();
    }

    /// <summary>Plans the model and returns the saved request's absolute path.</summary>
    public static string Request(StatechartSandbox sandbox, params string[] options) =>
        Plan(sandbox.Run([Spec, .. options]))["request"]!.GetValue<string>();

    public static string[] Missing(JsonObject plan) =>
        plan["missing"]!.AsArray().Select(item => item!["name"]!.GetValue<string>()).ToArray();

    /// <summary>The sandbox's dependency folder for this release's lock and RID.</summary>
    public static string Store(StatechartSandbox sandbox) => Path.Combine(sandbox.ManagedRoot("deps"), Assets.LockDigest, Rid);

    /// <summary>The sandbox's request store as dydo builds it, for rows that arrange or read its receipts.</summary>
    public static StatechartRequests Requests(StatechartSandbox sandbox) => new(Home(sandbox), Assets, Rid);

    public static StatechartHome Home(StatechartSandbox sandbox) =>
        new(sandbox.ManagedRoot("assets"), sandbox.ManagedRoot("deps"), sandbox.ManagedRoot("state"));

    /// <summary>The saved requests under the sandbox state root; empty when none was ever saved.</summary>
    public static string[] SavedRequests(StatechartSandbox sandbox)
    {
        var root = Path.Combine(sandbox.ManagedRoot("state"), "requests");
        return Directory.Exists(root) ? Directory.GetDirectories(root) : [];
    }

    /// <summary>
    /// Each component's locked URL and integrity, read straight from the release's embedded lock text rather than
    /// through dydo's own download selection: this platform's Node and Java rows, the checker and the renderer.
    /// </summary>
    public static IReadOnlyDictionary<string, (string Url, string Integrity)> Locked()
    {
        using var stream = typeof(StatechartAssets).Assembly.GetManifestResourceStream("Statechart/lock.json")!;
        var lockText = JsonNode.Parse(stream)!;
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

    /// <summary>The recovery command a skill refusal prints on a line of its own, ready to paste whatever the path holds.</summary>
    public static string InstallCommand(StatechartSandbox sandbox) => $"dydo statechart install-skill --root \"{sandbox.Project}\"";

    public static string Describe((int ExitCode, string Stdout, string Stderr) result) =>
        $"exit {result.ExitCode}\nstdout: {result.Stdout}\nstderr: {result.Stderr}";
}
