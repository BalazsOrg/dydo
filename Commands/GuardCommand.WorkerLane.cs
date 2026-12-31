namespace DynaDocs.Commands;

public static partial class GuardCommand
{
    internal static readonly string[] WorkerAllowedDydoSubcommands =
    [
        "check", "fix", "code-check", "gap-check", "test", "graph", "validate", "mode", "clean", "pr-ready", "token-limit", "merge",
        "survey", "statechart", "archive", "usage", "help", "version"
    ];

    internal static readonly string[] TopLevelOnlyDydoSubcommands =
        ["init", "adopt", "index", "guard", "map", "completions", "_complete"];

    internal static readonly string[] WorkerAllowedDydoOptions = ["-h", "--help", "--version"];

    private static readonly HashSet<string> WorkerAllowedDydoWords =
        new([.. WorkerAllowedDydoSubcommands, .. WorkerAllowedDydoOptions], StringComparer.Ordinal);

    internal static string[] WorkerRefusalLines(string blockedWord) =>
    [
        "BLOCKED: Sub-agents may run only these dydo commands: "
            + string.Join(", ", WorkerAllowedDydoSubcommands) + $" (plus {string.Join("/", WorkerAllowedDydoOptions)}).",
        $"  Not allowed here: dydo {blockedWord}",
        "  These belong to the top-level session that spawned you: "
            + string.Join(", ", TopLevelOnlyDydoSubcommands) + "."
    ];
}
