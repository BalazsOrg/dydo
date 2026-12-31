namespace DynaDocs.Commands;

using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using DynaDocs.Serialization;
using DynaDocs.Utils;

/// <summary>
/// What init and --join write for Codex beside its config: the committed hooks and the exec-policy rules.
/// </summary>
public static partial class InitCommand
{
    private const string CodexHooks = ".codex/hooks.json";
    private const string CodexRulesPath = ".codex/rules/dydo.rules";

    // QUIRK(Codex): it trusts a hook by the hash of its definition, and skips a changed one until somebody trusts it again.
    private static string? EditCodexHooks(JsonObject settings)
    {
        ConfigureGuardHook(settings, CodexGuardMatcher);
        ConfigureGuardHook(settings, CodexPostWriteMatcher, PostWriteHookCommand, "PostToolUse");
        RemoveDydoHooks(settings, "Stop", DydoStopHookCommand);
        return null;
    }

    private static void WriteCodexRules(string projectRoot, byte[]? source)
    {
        var path = Path.Combine(projectRoot, CodexRulesPath);
        var existing = StoredText.FromBytes(source)?.Text.TrimStart('\uFEFF') ?? "";
        var text = existing.ReplaceLineEndings("\n");
        if (text == CodexRules)
            return;

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        if (!string.IsNullOrWhiteSpace(text) && !ReleasedRulesHashes.Contains(Sha256(text)))
        {
            StoredText.RequireUnchanged(path, source);
            ConsoleOutput.WriteWarning($"  ! {CodexRulesPath} held rules dydo did not write. dydo rewrites that file, so they are kept in .codex/rules/{KeepCopy(path)}. Move them to another .rules file there.");
        }
        StoredText.RequireUnchanged(path, source);
        File.WriteAllText(path, existing.Contains("\r\n", StringComparison.Ordinal) ? CodexRules.ReplaceLineEndings("\r\n") : CodexRules);
    }

    private static readonly string[] ReleasedRulesHashes =
    [
        "17130f67ea6268952390eba42a88707f83bbef5591f0f559b7a3c9cd857c9793",
        "b852506f49ac71c494d0f9ba1f4cc2aaebedf13edc425289dc71e059dd1aa3db",
    ];

    private static string Sha256(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private static string KeepCopy(string path)
    {
        var copy = path + ".bak";
        for (var next = 2; File.Exists(copy) && !File.ReadAllBytes(copy).AsSpan().SequenceEqual(File.ReadAllBytes(path)); next++)
            copy = $"{path}.bak{next}";
        if (!File.Exists(copy))
            File.Copy(path, copy);
        return Path.GetFileName(copy);
    }

    // QUIRK(Codex): shell calls have come as Bash and as shell_command, and a name missing here or in the guard's list is never guarded.
    internal const string CodexShellTools = "shell_command|exec|local_shell|unified_exec";

    private const string CodexGuardMatcher = "Bash|apply_patch|Edit|Write|Agent|" + CodexShellTools;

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
