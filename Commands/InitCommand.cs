namespace DynaDocs.Commands;

using System.CommandLine;
using System.Text;
using DynaDocs.Models;
using DynaDocs.Serialization;
using DynaDocs.Services;
using DynaDocs.Utils;

public static partial class InitCommand
{
    public static Command Create()
    {
        var integrationArgument = new Argument<string>("integration")
        {
            Arity = ArgumentArity.ExactlyOne,
            Description = "Integration to configure (claude, codex, all, none)"
        };

        var joinOption = new Option<bool>("--join")
        {
            Description = "Join an existing DynaDocs project as a new team member"
        };

        var command = new Command("init", "Initialize DynaDocs with specified integration");
        command.Arguments.Add(integrationArgument);
        command.Options.Add(joinOption);

        command.SetAction(parseResult =>
        {
            var integration = parseResult.GetValue(integrationArgument)!;
            var join = parseResult.GetValue(joinOption);

            return join
                ? ExecuteJoin(integration)
                : ExecuteInit(integration);
        });

        return command;
    }

    private static int ExecuteInit(string integration)
    {
        if (!IsValidIntegration(integration))
            return IntegrationError(integration);
        integration = integration.ToLowerInvariant();

        var configService = new ConfigService();
        var existingConfig = configService.FindConfigFile();
        if (existingConfig != null)
        {
            ConsoleOutput.WriteError($"DynaDocs already initialized. Config found at: {existingConfig}");
            Console.WriteLine("Use 'dydo init <integration> --join' to add an integration to this project or wire up this machine.");
            return ExitCodes.ToolError;
        }

        Console.WriteLine();
        Console.WriteLine("DynaDocs Setup");
        Console.WriteLine(new string('─', 14));
        Console.WriteLine();
        Console.WriteLine("Creating...");

        try
        {
            var projectRoot = Environment.CurrentDirectory;
            var config = ConfigFactory.CreateDefault();
            config.DydoVersion = DydoVersion.Current;
            var integrations = ExpandIntegrations(integration);
            foreach (var name in integrations)
                config.Integrations[name] = true;

            var hostSettings = CheckedHostSettings(projectRoot, integrations);

            var configPath = Path.Combine(projectRoot, ConfigService.ConfigFileName);
            configService.SaveConfig(config, configPath);
            Console.WriteLine($"  ✓ {ConfigService.ConfigFileName}");

            ScaffoldProject(config, projectRoot, integrations);
            WriteHostSettings(hostSettings, projectRoot, integrations);
            PrintInitSummary(integrations);

            return ExitCodes.Success;
        }
        catch (Exception ex)
        {
            ConsoleOutput.WriteError($"Error: {ex.Message}");
            return ExitCodes.ToolError;
        }
    }

    private static string[] ExpandIntegrations(string integration) =>
        integration == "all" ? ["claude", "codex"] : [integration];

    private static void ScaffoldProject(DydoConfig config,
        string projectRoot, string[] integrations)
    {
        WriteEntryPoint(projectRoot);
        if (integrations.Contains("claude"))
            ReconcileClaudeEntryFiles(projectRoot);

        var dydoRoot = Path.Combine(projectRoot, config.Structure.Root);
        Directory.CreateDirectory(dydoRoot);

        var scaffolder = new FolderScaffolder();
        scaffolder.Scaffold(dydoRoot);
        Console.WriteLine($"  ✓ {config.Structure.Root}/ documentation structure");

        WriteIfNotExists(
            Path.Combine(dydoRoot, "files-off-limits.md"),
            () => ScaffoldTree.Read("Scaffold/dydo/files-off-limits.md"),
            "files-off-limits.md (security config)");

        UpdateGitignore(projectRoot, config.Structure.Root, integrations);
        Console.WriteLine($"  ✓ Updated .gitignore (agents/, local state)");
    }

    private static void PrintInitSummary(string[] integrations)
    {
        Console.WriteLine();
        Console.WriteLine("Documentation funnel created:");
        Console.WriteLine("  AGENTS.md -> dydo/index.md (orientation) -> the docs");
        if (integrations.Contains("claude"))
            Console.WriteLine("  Claude Code 2.1.281 or later reads AGENTS.md; earlier versions may read only CLAUDE.md.");
        Console.WriteLine();
        Console.WriteLine("Next steps:");
        Console.WriteLine("  1. Customize dydo/understand/architecture.md for your project");
        Console.WriteLine();

        var completionResult = ShellCompletionInstaller.Install();
        if (completionResult != null)
            Console.WriteLine($"  {completionResult}");
    }

    // Join wires this machine's integration into an already-initialized project (a fresh clone,
    // or a second integration) without re-scaffolding or overwriting the tree.
    internal static int ExecuteJoin(string integration, Action? beforeConfigCommit = null)
    {
        if (!IsValidIntegration(integration))
            return IntegrationError(integration);
        integration = integration.ToLowerInvariant();

        var configService = new ConfigService();
        var configPath = configService.FindConfigFile();
        if (configPath == null)
        {
            ConsoleOutput.WriteError("No DynaDocs project found. Run 'dydo init <integration>' first to create one.");
            return ExitCodes.ToolError;
        }

        Console.WriteLine();
        Console.WriteLine("Joining DynaDocs project...");
        Console.WriteLine();

        try
        {
            var projectRoot = Path.GetDirectoryName(configPath)!;
            var integrations = ExpandIntegrations(integration);
            var config = configService.LoadConfig(projectRoot);
            var hostSettings = CheckedHostSettings(projectRoot, integrations);

            if (integrations.Contains("claude") || integrations.Contains("codex"))
                WriteEntryPoint(projectRoot);

            if (integrations.Contains("claude"))
                ReconcileClaudeEntryFiles(projectRoot);

            UpdateGitignore(projectRoot, ConfigFileLocator.RootFolder(config?.Structure.Root ?? ""), integrations);

            // Joining wires this machine, but the integration set is project state: record it
            // so dydo.json reflects every integration the project actually uses (issue 0300).
            var pendingConfig = config != null && integrations.Any(name => !config.Integrations.GetValueOrDefault(name))
                ? config
                : null;
            if (pendingConfig != null)
            {
                foreach (var name in integrations)
                    pendingConfig.Integrations[name] = true;
                Console.WriteLine($"  ✓ Recorded integration(s) in {ConfigService.ConfigFileName}: {string.Join(", ", integrations)}");
            }

            var completionResult = ShellCompletionInstaller.Install();
            if (completionResult != null)
            {
                Console.WriteLine();
                Console.WriteLine($"  {completionResult}");
            }

            if (pendingConfig != null)
            {
                beforeConfigCommit?.Invoke();
                configService.SaveConfig(pendingConfig, configPath);
            }

            WriteHostSettings(hostSettings, projectRoot, integrations);

            return ExitCodes.Success;
        }
        catch (Exception ex)
        {
            ConsoleOutput.WriteError($"Error: {ex.Message}");
            return ExitCodes.ToolError;
        }
    }

    private static int IntegrationError(string integration)
    {
        ConsoleOutput.WriteError($"Unknown integration: {integration}. Valid options: claude, codex, all, none");
        return ExitCodes.ToolError;
    }

    private static bool IsValidIntegration(string integration)
    {
        return integration.ToLowerInvariant() switch
        {
            "claude" => true,
            "codex" => true,
            "all" => true,
            "none" => true,
            _ => false
        };
    }

    // Content is the file's bytes in its own encoding; Notice is the one line init and join print
    // when a setting overrode the user's value.
    private sealed record HostSetting(string Path, byte[] Content, string? Notice);

    // The edit of each settings file, every one tried here before init writes anything, so a file it must
    // refuse leaves the project as it was. Each edit reads its file again when it is written: two of the paths
    // may be one file, and the second edit then builds on the first (DYD-4522). The committed Claude file
    // comes after the local one, whose edit takes the guard out.
    private static List<Func<HostSetting?>> CheckedHostSettings(string projectRoot, string[] integrations)
    {
        var edits = new List<Func<HostSetting?>>();
        if (integrations.Contains("claude"))
        {
            edits.Add(() => PrepareJsonSettings(projectRoot, ClaudeSettingsEntry, EditClaudeLocalSettings));
            edits.Add(() => PrepareJsonSettings(projectRoot, ClaudeSettings, EditClaudeSettings));
        }
        if (integrations.Contains("codex"))
        {
            edits.Add(() => PrepareJsonSettings(projectRoot, CodexHooks, EditCodexHooks));
            edits.Add(() => PrepareCodexSettings(projectRoot));
        }
        foreach (var edit in edits)
            edit();
        return edits;
    }

    private static void WriteHostSettings(List<Func<HostSetting?>> edits, string projectRoot, string[] integrations)
    {
        foreach (var edit in edits)
        {
            if (edit() is not { } setting)
                continue;
            WriteHostSetting(setting, projectRoot);
            if (setting.Notice != null)
                Console.WriteLine(setting.Notice);
        }
        if (integrations.Contains("claude"))
            Console.WriteLine("  ✓ Claude Code hooks configured");
        if (integrations.Contains("codex"))
        {
            WriteCodexRules(projectRoot);
            Console.WriteLine("  - Codex hooks configured");
        }
    }

    // Each host's guard has its own command, so one file cannot serve both. Links and hard links hide that two
    // paths are one file; a write to one host's file that changes the other's shows it, and is taken back.
    private static void WriteHostSetting(HostSetting setting, string projectRoot)
    {
        string[] others = setting.Path == Path.Combine(projectRoot, CodexHooks) ? [ClaudeSettings, ClaudeSettingsEntry] : [CodexHooks];
        var before = others.Select(other => (Name: other, Content: ContentOf(Path.Combine(projectRoot, other)))).ToList();
        var original = ContentOf(setting.Path);
        Directory.CreateDirectory(Path.GetDirectoryName(setting.Path)!);
        File.WriteAllBytes(setting.Path, setting.Content);

        var shared = before.FirstOrDefault(other => ContentOf(Path.Combine(projectRoot, other.Name)) != other.Content).Name;
        if (original == null || shared == null)
            return;
        File.WriteAllBytes(setting.Path, Convert.FromBase64String(original));
        throw new InvalidDataException($"{Path.GetRelativePath(projectRoot, setting.Path).Replace('\\', '/')} and {shared} are one file, which cannot hold each host's own guard hook. It is as it was. Make them two files, then run 'dydo init' again with --join.");
    }

    // A file's bytes in a form that compares by value; null for one that is missing or cannot be read.
    private static string? ContentOf(string path)
    {
        try
        {
            return File.Exists(path) ? Convert.ToBase64String(File.ReadAllBytes(path)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string MemoryOffNotice(string relativePath, string found) =>
        $"  ✓ Turned native memory off: {relativePath} had {found}, now false (DR 055)";

    private static InvalidDataException HostSettingError(string path, string required, string found) =>
        new($"Invalid {path}: required {required}; found {found}. The file is as it was, and dydo wrote nothing.");

    // The guard, in both hosts, is committed wiring that works from a fresh clone: Claude's in
    // .claude/settings.json, Codex's in .codex/hooks.json. settings.local.json stays machine-local
    // for the allow list init writes there (ruling 2026-10-27, reversing issue 0303).
    private const string ClaudeSettingsEntry = ".claude/settings.local.json";

    // setup-skills.mjs always projects the authored /skills tree into BOTH host-local discovery
    // directories, regardless of which host is wired; neither is source, so both must stay out of
    // every project's commits in every init mode, including 'none'.
    private const string ClaudeSkillsEntry = "/.claude/skills/";
    private const string CodexSkillsEntry = "/.agents/skills/";

    private static void UpdateGitignore(string projectRoot, string dydoRoot, string[] integrations)
    {
        var gitignorePath = Path.Combine(projectRoot, ".gitignore");
        var sections = new List<(string Comment, string Entry)>
        {
            ("# DynaDocs agent workspaces (local state)", $"{dydoRoot}/agents/"),
            ("# DynaDocs runtime state", $"{dydoRoot}/_system/.local/"),
            ("# Claude Code skill projection (machine-local, wired by setup-skills.mjs)", ClaudeSkillsEntry),
            ("# Codex skill projection (machine-local, wired by setup-skills.mjs)", CodexSkillsEntry),
        };
        if (integrations.Contains("claude"))
            sections.Add(("# Claude Code personal settings (machine-local, wired by 'dydo init claude --join')", ClaudeSettingsEntry));

        var original = StoredText.Read(gitignorePath);
        var stored = original?.Text ?? "";
        var content = stored;

        foreach (var (comment, entry) in sections)
        {
            if (content.Contains(entry))
                continue;

            if (content.Length > 0 && !content.EndsWith('\n'))
                content += '\n';
            if (content.Length > 0)
                content += '\n';

            content += $"{comment}\n{entry}\n";
        }

        if (content == stored)
            return;
        // Git reads .gitignore as UTF-8, so a UTF-16 file becomes that. Otherwise the user's bytes stay and
        // dydo's lines are added after them: bytes that are not UTF-8 would not survive a rewrite.
        if (original is { Exact: true, Encoding: not UTF8Encoding })
            File.WriteAllText(gitignorePath, content.TrimStart('\uFEFF'));
        else
            File.AppendAllText(gitignorePath, content[stored.Length..]);
    }

    private static void WriteIfNotExists(string path, Func<string> contentFactory, string label)
    {
        if (!File.Exists(path))
        {
            File.WriteAllText(path, contentFactory());
            Console.WriteLine($"  ✓ {label}");
        }
    }

    private static void WriteEntryPoint(string projectRoot) =>
        WriteIfNotExists(
            Path.Combine(projectRoot, "AGENTS.md"),
            () => ScaffoldTree.EntryPoint(Path.GetFileName(projectRoot)),
            "AGENTS.md (entry point)");
}
