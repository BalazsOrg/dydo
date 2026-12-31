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

    internal static int ExecuteInit(string integration, Action? beforeWrite = null)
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

            var files = CheckSetupFiles(projectRoot, integrations, null, beforeWrite);

            ScaffoldProject(config, projectRoot, integrations, files.Ignore);
            WriteHostSettings(files, projectRoot, integrations);
            ConfigService.SaveIfUnchanged(config, Path.Combine(projectRoot, ConfigService.ConfigFileName), null);
            Console.WriteLine($"  ✓ {ConfigService.ConfigFileName}");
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
        string projectRoot, string[] integrations, byte[]? ignore)
    {
        if (!WriteEntryPoint(projectRoot, config.Structure.Root))
            ConsoleOutput.WriteWarning("  ! Kept your existing AGENTS.md. If it has no link to the docs, add [dydo/index.md](dydo/index.md).");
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

        UpdateGitignore(projectRoot, config.Structure.Root, integrations, ignore);
        Console.WriteLine($"  ✓ Updated .gitignore (agents/, local state)");
    }

    private static void PrintInitSummary(string[] integrations)
    {
        Console.WriteLine();
        Console.WriteLine("Documentation starts at dydo/index.md.");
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

    internal static int ExecuteJoin(string integration, Action? beforeWrite = null)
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
            var config = ConfigService.ReadFile(configPath, out var original);
            var docsRoot = ConfigFileLocator.RootFolder(config.Structure.Root);
            var files = CheckSetupFiles(projectRoot, integrations, original, beforeWrite);

            if (integrations.Contains("claude") || integrations.Contains("codex"))
                WriteEntryPoint(projectRoot, docsRoot);

            if (integrations.Contains("claude"))
                ReconcileClaudeEntryFiles(projectRoot);

            UpdateGitignore(projectRoot, docsRoot, integrations, files.Ignore);

            var completionResult = ShellCompletionInstaller.Install();
            if (completionResult != null)
            {
                Console.WriteLine();
                Console.WriteLine($"  {completionResult}");
            }

            if (integrations.Any(name => !config.Integrations.GetValueOrDefault(name)))
            {
                foreach (var name in integrations)
                    config.Integrations[name] = true;
                ConfigService.SaveIfUnchanged(config, configPath, original);
                Console.WriteLine($"  ✓ Recorded integration(s) in {ConfigService.ConfigFileName}: {string.Join(", ", integrations)}");
            }

            WriteHostSettings(files, projectRoot, integrations);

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

    private sealed record HostSetting(string Path, byte[]? Original, byte[]? Content, string? Notice);
    private sealed record SetupFiles(List<HostSetting> Hosts, byte[]? Ignore, byte[]? Rules);

    private static SetupFiles CheckSetupFiles(string projectRoot, string[] integrations, byte[]? config,
        Action? beforeWrite)
    {
        var hosts = new List<HostSetting>();
        var ignorePath = Path.Combine(projectRoot, ".gitignore");
        var ignore = StoredText.ReadBytes(ignorePath);
        var rulesPath = Path.Combine(projectRoot, CodexRulesPath);
        byte[]? rules = null;
        if (integrations.Contains("claude"))
        {
            CheckClaudeFiles(projectRoot);
            hosts.Add(PrepareJsonSettings(projectRoot, ClaudeSettingsEntry, EditClaudeLocalSettings));
            hosts.Add(PrepareJsonSettings(projectRoot, ClaudeSettings, EditClaudeSettings));
        }
        if (integrations.Contains("codex"))
        {
            hosts.Add(PrepareJsonSettings(projectRoot, CodexHooks, EditCodexHooks));
            hosts.Add(PrepareCodexSettings(projectRoot));
            rules = StoredText.ReadBytes(rulesPath);
        }

        beforeWrite?.Invoke();
        StoredText.RequireUnchanged(Path.Combine(projectRoot, ConfigService.ConfigFileName), config);
        StoredText.RequireUnchanged(ignorePath, ignore);
        foreach (var host in hosts)
            StoredText.RequireUnchanged(host.Path, host.Original);
        if (integrations.Contains("codex"))
            StoredText.RequireUnchanged(rulesPath, rules);
        return new SetupFiles(hosts, ignore, rules);
    }

    private static void WriteHostSettings(SetupFiles files, string projectRoot, string[] integrations)
    {
        foreach (var setting in files.Hosts)
        {
            WriteHostSetting(setting, projectRoot);
            if (setting.Notice != null)
                Console.WriteLine(setting.Notice);
        }
        if (integrations.Contains("claude"))
            Console.WriteLine("  ✓ Claude Code hooks configured");
        if (integrations.Contains("codex"))
        {
            WriteCodexRules(projectRoot, files.Rules);
            Console.WriteLine("  ✓ Codex hooks configured");
        }
        foreach (var warning in ValidationService.IgnoredHooks(projectRoot, integrations))
            ConsoleOutput.WriteWarning($"  ! {warning.File}: {warning.Message}");
    }

    private static void WriteHostSetting(HostSetting setting, string projectRoot)
    {
        if (setting.Content == null)
            return;
        var others = new[] { ClaudeSettings, ClaudeSettingsEntry, CodexHooks }
            .Where(other => Path.Combine(projectRoot, other) != setting.Path);
        var before = others.Select(other => (Name: other, Content: ContentOf(Path.Combine(projectRoot, other)))).ToList();
        Directory.CreateDirectory(Path.GetDirectoryName(setting.Path)!);
        StoredText.RequireUnchanged(setting.Path, setting.Original);
        File.WriteAllBytes(setting.Path, setting.Content);

        var shared = before.FirstOrDefault(other => ContentOf(Path.Combine(projectRoot, other.Name)) != other.Content).Name;
        if (setting.Original == null || shared == null)
            return;
        StoredText.RequireUnchanged(setting.Path, setting.Content);
        File.WriteAllBytes(setting.Path, setting.Original);
        throw new InvalidDataException($"{Path.GetRelativePath(projectRoot, setting.Path).Replace('\\', '/')} and {shared} are one file. It is as it was. Make them two files, then repeat the same command.");
    }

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

    private const string ClaudeSettingsEntry = ".claude/settings.local.json";

    private const string ClaudeSkillsEntry = "/.claude/skills/";
    private const string CodexSkillsEntry = "/.agents/skills/";

    private static void UpdateGitignore(string projectRoot, string dydoRoot, string[] integrations,
        byte[]? source)
    {
        var gitignorePath = Path.Combine(projectRoot, ".gitignore");
        var root = PathUtils.CollapseRelativeSegments(dydoRoot);
        var sections = new List<(string Comment, string Entry)>
        {
            ("# DynaDocs agent workspaces (local state)", $"{root}/agents/"),
            ("# DynaDocs runtime state", $"{root}/_system/.local/"),
            ("# Claude Code skill projection (machine-local, wired by setup-skills.mjs)", ClaudeSkillsEntry),
            ("# Codex skill projection (machine-local, wired by setup-skills.mjs)", CodexSkillsEntry),
        };
        if (integrations.Contains("claude"))
            sections.Add(("# Claude Code personal settings (machine-local, wired by 'dydo init claude --join')", ClaudeSettingsEntry));

        var original = StoredText.FromBytes(source);
        var stored = original?.Text ?? "";
        var lines = stored.TrimStart('\uFEFF').ReplaceLineEndings("\n").Split('\n');
        var newline = stored.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var content = stored;

        foreach (var (comment, entry) in sections)
        {
            if (lines.Contains(entry) || lines.Contains("!" + entry))
                continue;

            if (content.Length > 0 && !content.EndsWith('\n'))
                content += newline;
            if (content.Length > 0)
                content += newline;

            content += $"{comment}{newline}{entry}{newline}";
        }

        if (content == stored)
            return;
        StoredText.RequireUnchanged(gitignorePath, source);
        // QUIRK(Git): it reads an ignore file as UTF-8, whatever its byte order mark says.
        if (original is { Exact: true, Encoding: not UTF8Encoding })
            File.WriteAllText(gitignorePath, content.TrimStart('\uFEFF'));
        else
            File.AppendAllText(gitignorePath, content[stored.Length..]);
    }

    private static bool WriteIfNotExists(string path, Func<string> contentFactory, string label)
    {
        if (File.Exists(path))
            return false;
        File.WriteAllText(path, contentFactory());
        Console.WriteLine($"  ✓ {label}");
        return true;
    }

    private static bool WriteEntryPoint(string projectRoot, string docsRoot) =>
        WriteIfNotExists(
            Path.Combine(projectRoot, "AGENTS.md"),
            () => ScaffoldTree.EntryPoint(Path.GetFileName(projectRoot), docsRoot),
            "AGENTS.md (entry point)");
}
