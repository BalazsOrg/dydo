namespace DynaDocs.Commands;

using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using DynaDocs.Utils;

/// <summary>
/// What init and --join write for Codex beside its config: the committed hooks and the exec-policy rules.
/// </summary>
public static partial class InitCommand
{
    private const string CodexHooks = ".codex/hooks.json";

    // Written as an edit of the committed text: Codex trusts its hooks by hash, so a rewrite that
    // reflowed or re-escaped the project's own hooks would ask every machine to trust them again.
    private static string? EditCodexHooks(JsonObject settings)
    {
        ConfigureGuardHook(settings, CodexGuardMatcher);
        ConfigureGuardHook(settings, CodexPostWriteMatcher, PostWriteHookCommand, "PostToolUse");
        RemoveDydoHooks(settings, "Stop", DydoStopHookCommand);
        return null;
    }

    private static void WriteCodexRules(string projectRoot)
    {
        const string relativePath = ".codex/rules/dydo.rules";
        var path = Path.Combine(projectRoot, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var existing = File.Exists(path) ? File.ReadAllText(path) : "";
        var text = existing.ReplaceLineEndings("\n");
        if (text == CodexRules)
            return;

        if (!string.IsNullOrWhiteSpace(text) && !ReleasedRulesHashes.Contains(Sha256(text)))
            ConsoleOutput.WriteWarning($"  ! {relativePath} held rules dydo did not write. dydo rewrites that file, so they are kept in .codex/rules/{KeepCopy(path)}. Move them to another .rules file there.");
        File.WriteAllText(path, existing.Contains("\r\n", StringComparison.Ordinal) ? CodexRules.ReplaceLineEndings("\r\n") : CodexRules);
    }

    // The rules earlier releases wrote, LF endings: replaced without a copy, since no user wrote them.
    private static readonly string[] ReleasedRulesHashes =
    [
        "17130f67ea6268952390eba42a88707f83bbef5591f0f559b7a3c9cd857c9793", // v3.5.0 .. v3.5.1
        "b852506f49ac71c494d0f9ba1f4cc2aaebedf13edc425289dc71e059dd1aa3db", // v3.6.0
    ];

    private static string Sha256(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    // Copies the file beside itself under the first free .bak name and returns that name. An earlier copy
    // of the same bytes will do; one that differs is never overwritten.
    private static string KeepCopy(string path)
    {
        var copy = path + ".bak";
        for (var next = 2; File.Exists(copy) && !File.ReadAllBytes(copy).AsSpan().SequenceEqual(File.ReadAllBytes(path)); next++)
            copy = $"{path}.bak{next}";
        if (!File.Exists(copy))
            File.Copy(path, copy);
        return Path.GetFileName(copy);
    }

    // Codex emits shell execution under several tool names depending on mode (shell_command
    // interactive/exec, plus the code-mode aliases exec, local_shell, unified_exec). All must be in
    // the matcher or the hook never binds on Codex's shell lane, silently (issue 0295). Keep them in
    // lockstep with GuardCommand.ShellTools, which routes them to the shell analyzer.
    internal const string CodexShellTools = "shell_command|exec|local_shell|unified_exec";

    // The documented Codex names come first (shell and unified exec arrive as Bash, apply_patch
    // also as Edit/Write, spawn_agent as Agent). The shell names above stay too: the documented
    // reading is unproven against the installed Codex (issue 0295). Claude-only names (Read, Glob,
    // Grep, PowerShell, plan mode) are left out because Codex never emits them.
    private const string CodexGuardMatcher = "Bash|apply_patch|Edit|Write|Agent|" + CodexShellTools;

    // Codex's exec-policy allow rules for dydo clean and dydo merge, committed beside .codex/hooks.json.
    // Codex loads project rules only when the project's .codex/ layer is trusted, as it does the hooks.
    // dydo owns the file, preserves matching bytes and restores stale content in the checkout's line endings;
    // text no dydo wrote is copied beside it first.
    // The merge rule also names dydo.exe: Codex matches the argv's first word as written,
    // and Windows sessions write either.
    internal const string CodexRules =
        "# Written by dydo init codex; dydo rewrites this file on every init and --join.\n"
        + "prefix_rule(\n"
        + "    pattern = [[\"dydo\", \"dydo.exe\"], \"archive\"],\n"
        + "    decision = \"allow\",\n"
        + "    justification = \"dydo archive verifies self-contained recovery before deletion; restore is create-only\",\n"
        + "    match = [\"dydo archive branch topic\", \"dydo archive worktree tree\", \"dydo archive list\", \"dydo archive restore ID\", \"dydo.exe archive list\"],\n"
        + "    not_match = [\"dydo init codex\"],\n"
        + ")\n"
        + "# dydo clean archives uncommitted work and keeps unmerged branches before it removes a\n"
        + "# worktree, so it runs without an approval prompt.\n"
        + "prefix_rule(\n"
        + "    pattern = [\"dydo\", \"clean\"],\n"
        + "    decision = \"allow\",\n"
        + "    justification = \"dydo clean archives uncommitted work and keeps unmerged branches before it removes a worktree\",\n"
        + "    match = [\"dydo clean --dry-run\", \"dydo clean --all\"],\n"
        + "    not_match = [\"dydo init codex\"],\n"
        + ")\n"
        + "# dydo merge refuses in code everything but a reviewed, green PR into a feature/* branch, so it\n"
        + "# runs without an approval prompt.\n"
        + "prefix_rule(\n"
        + "    pattern = [[\"dydo\", \"dydo.exe\"], \"merge\"],\n"
        + "    decision = \"allow\",\n"
        + "    justification = \"dydo merge merges a reviewed PR into a feature/* branch only; master, main and the default branch are refused in code\",\n"
        + "    match = [\"dydo merge 12 --match-head-commit 0123456789abcdef0123456789abcdef01234567 --match-base-commit fedcba9876543210fedcba9876543210fedcba98\", \"dydo.exe merge 12 --match-head-commit 0123456789abcdef0123456789abcdef01234567 --match-base-commit fedcba9876543210fedcba9876543210fedcba98\"],\n"
        + "    not_match = [\"dydo init codex\"],\n"
        + ")\n";
}
