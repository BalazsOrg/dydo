namespace DynaDocs.Commands;

using System.CommandLine;
using DynaDocs.Services;
using DynaDocs.Utils;

public static class CheckCommand
{
    public static Command Create()
    {
        var pathArgument = new Argument<string?>("path")
        {
            DefaultValueFactory = _ => null,
            Description = "Path to docs folder or file to check"
        };

        var rootOption = new Option<string?>("--root")
        {
            Description = "Check the dydo project containing this directory or file instead of the current one"
        };

        var command = new Command("check", "Validate documentation and report violations");
        var baseOption = new Option<string?>("--base")
        {
            Description = "Warn when explained code changed since the merge base with this ref"
        };
        command.Arguments.Add(pathArgument);
        command.Options.Add(rootOption);
        command.Options.Add(baseOption);

        command.SetAction(parseResult =>
        {
            var path = parseResult.GetValue(pathArgument);
            var root = parseResult.GetValue(rootOption);
            return Execute(path, root, parseResult.GetValue(baseOption));
        });

        return command;
    }

    private static int Execute(string? path, string? root, string? baseRef)
    {
        try
        {
            var projectRoot = PathUtils.ResolveCommandRoot(root);
            if (projectRoot == null)
                return ExitCodes.ToolError;

            var configService = ConfigService.WithinRepositoryOf(projectRoot);
            var config = configService.LoadConfigStrict(projectRoot);
            var configHasErrors = ValidateConfig(config);
            var evidenceProblems = PrReadyCheck.EvidenceProblems(projectRoot);
            foreach (var problem in evidenceProblems)
                ConsoleOutput.WriteError(problem);

            var docsOutcome = ValidateDocs(path, projectRoot, baseRef, configService);
            if (docsOutcome.IsToolError)
                return ExitCodes.ToolError;

            return WriteSummary(
                configHasErrors || docsOutcome.HasErrors || evidenceProblems.Count > 0,
                docsOutcome.HasWarnings);
        }
        catch (Exception ex)
        {
            ConsoleOutput.WriteError($"Error: {ex.Message}");
            return ExitCodes.ToolError;
        }
    }

    private static bool ValidateConfig(Models.DydoConfig? config)
    {
        if (config == null) return false;
        var errors = CheckConfigValidator.Validate(config);
        if (errors.Count == 0) return false;
        Console.WriteLine("Checking dydo.json...");
        foreach (var error in errors)
            ConsoleOutput.WriteError($"  {error}");
        Console.WriteLine();
        return true;
    }

    private record DocsOutcome(bool IsToolError, bool HasErrors, bool HasWarnings);

    private static DocsOutcome ValidateDocs(string? path, string projectRoot, string? baseRef, IConfigService config)
    {
        if (DocsFolder.Missing(projectRoot) is { } missing)
        {
            ConsoleOutput.WriteError(MissingDocs(PathUtils.NormalizePath(Path.GetRelativePath(projectRoot, missing))));
            return new DocsOutcome(false, true, false);
        }

        var basePath = DocsFolder.Find(projectRoot);
        var reportScope = ResolveReportScope(path);

        if (!string.IsNullOrEmpty(path) && reportScope == null)
        {
            ConsoleOutput.WriteError($"Path not found: {path}");
            return new DocsOutcome(true, false, false);
        }
        if (basePath != null && reportScope != null)
        {
            if (PathContainment.ScopeWithin(basePath, reportScope))
                reportScope = null;
            else if (!PathContainment.ScopeWithin(reportScope, basePath))
            {
                ConsoleOutput.WriteError($"Path is outside the docs tree: {path}");
                return new DocsOutcome(true, false, false);
            }
        }
        if (basePath == null)
        {
            Console.WriteLine("No docs folder found.");
            return new DocsOutcome(false, false, false);
        }

        Console.WriteLine($"Checking {reportScope ?? basePath}...");
        Console.WriteLine();
        var result = CheckDocValidator.Validate(basePath, config, reportScope, baseRef);
        ConsoleOutput.WriteViolations(result);
        return new DocsOutcome(false, result.HasErrors, result.WarningCount > 0);
    }

    private static string MissingDocs(string path) => path.EndsWith("index.md", StringComparison.Ordinal)
        ? $"{path} is missing, so no document was checked: dydo.json names that folder for the docs. Add the file and check again."
        : $"There is no folder {path}/, so no document was checked: dydo.json names it for the docs. "
            + "Create it with an index.md, or correct structure.root in dydo.json, and check again.";

    private static int WriteSummary(bool hasErrors, bool hasWarnings)
    {
        Console.WriteLine();
        if (hasErrors)
        {
            Console.WriteLine("Found errors.");
            return ExitCodes.ValidationErrors;
        }
        Console.WriteLine(hasWarnings ? "Found warnings (no errors)." : "All checks passed.");
        return ExitCodes.Success;
    }

    private static string? ResolveReportScope(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return null;
        if (File.Exists(path) || Directory.Exists(path))
            return Path.GetFullPath(path);
        return null;
    }
}
