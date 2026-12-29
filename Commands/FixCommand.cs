namespace DynaDocs.Commands;

using System.CommandLine;
using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Utils;

public static class FixCommand
{
    public static Command Create()
    {
        var pathArgument = new Argument<string?>("path")
        {
            DefaultValueFactory = _ => null,
            Description = "Path to docs folder or file to fix"
        };

        var command = new Command("fix", "Auto-fix documentation issues where possible");
        command.Arguments.Add(pathArgument);

        command.SetAction(parseResult =>
        {
            var path = parseResult.GetValue(pathArgument);
            return Execute(path);
        });

        return command;
    }

    private static int Execute(string? path)
    {
        try
        {
            var scope = ResolveScope(path, out var scopeError);
            if (scope == null)
            {
                ConsoleOutput.WriteError(scopeError ?? DocsFolder.Problem(Environment.CurrentDirectory, "nothing was fixed") ?? "Could not find docs folder.");
                return ExitCodes.ToolError;
            }

            DocsFolder.RequireWritableRoot(scope.CorpusRoot);
            Console.WriteLine($"Fixing {scope.FilePath ?? scope.DirectoryPath ?? scope.CorpusRoot}...");
            Console.WriteLine();

            var configService = ConfigService.WithinRepositoryOf(Environment.CurrentDirectory);
            var scanner = new DocScanner(new MarkdownParser(), configService);
            var selected = scope.FilePath ?? scope.DirectoryPath;
            if (selected != null && (scanner.Excluded(scope.CorpusRoot, selected) ||
                !PathContainment.Same(PathContainment.Real(selected), Path.Combine(PathContainment.Real(scope.CorpusRoot),
                    Path.GetRelativePath(scope.CorpusRoot, selected)))))
            {
                ConsoleOutput.WriteError($"Refusing excluded or linked path: {selected}");
                return ExitCodes.ToolError;
            }
            var resolutionCorpus = scanner.ScanDirectory(scope.CorpusRoot);
            var docs = SelectDocs(scope, resolutionCorpus);
            if (docs == null)
                return ExitCodes.ToolError;

            if (configService.LoadConfig(scope.CorpusRoot) is { } config)
                foreach (var problem in CheckConfigValidator.Validate(config))
                    ConsoleOutput.WriteWarning(problem);

            Console.WriteLine("FIXED:");

            var renamedFilePath = scope.FilePath == null ? null : GetKebabDestination(scope.FilePath);
            var (renamed, nameConflicts) = FixFileHandler.FixNaming(docs, scope.CorpusRoot, scanner);
            var fixedCount = renamed;

            if (renamedFilePath != null && renamed == 1)
                scope = scope with { FilePath = renamedFilePath };

            resolutionCorpus = scanner.ScanDirectory(scope.CorpusRoot);
            docs = SelectDocs(scope, resolutionCorpus);
            if (docs == null)
                return ExitCodes.ToolError;

            var (linksConverted, manualFixes, undecodable) = FixFileHandler.FixWikilinks(docs, resolutionCorpus);
            if (linksConverted > 0)
            {
                ConsoleOutput.WriteSuccess($"  ✓ Converted {linksConverted} wikilinks to relative paths");
                fixedCount += linksConverted;
            }

            resolutionCorpus = scanner.ScanDirectory(scope.CorpusRoot);
            docs = SelectDocs(scope, resolutionCorpus);
            if (docs == null)
                return ExitCodes.ToolError;

            var manualFixNeeded = manualFixes;
            manualFixNeeded.AddRange(undecodable);
            manualFixNeeded.AddRange(nameConflicts);
            manualFixNeeded.AddRange(FixFileHandler.FindManualFixes(docs));

            Console.WriteLine();
            Console.WriteLine($"Fixed {fixedCount} issues automatically.");

            if (manualFixNeeded.Count > 0)
            {
                Console.WriteLine();
                ConsoleOutput.WriteWarning("NEEDS MANUAL FIX:");
                foreach (var item in manualFixNeeded.Distinct())
                {
                    Console.WriteLine($"  ✗ {item}");
                }
                Console.WriteLine();
                Console.WriteLine($"{manualFixNeeded.Distinct().Count()} issues require manual attention.");
            }

            if (nameConflicts.Count > 0)
                return ExitCodes.ValidationErrors;
            return undecodable.Count > 0 ? ExitCodes.ValidationErrors : ExitCodes.Success;
        }
        catch (Exception ex)
        {
            ConsoleOutput.WriteError($"Error: {ex.Message}");
            return ExitCodes.ToolError;
        }
    }

    private static FixScope? ResolveScope(string? path, out string? error)
    {
        error = null;
        var start = Environment.CurrentDirectory;
        var root = DocsFolder.Find(start);
        if (root == null) return null;
        if (string.IsNullOrEmpty(path)) return new FixScope(root, null, null);

        var full = Path.GetFullPath(path);
        var project = DocsFolder.ProjectDirectory(start);
        if (!PathContainment.ScopeWithin(full, project))
        {
            var real = PathContainment.Real(path, start);
            var realProject = PathContainment.Real(project);
            if (PathContainment.Within(real, realProject))
                full = Path.Combine(project, Path.GetRelativePath(realProject, real));
        }
        if (Directory.Exists(full) && PathContainment.ScopeWithin(full, project) && PathContainment.ScopeWithin(root, full))
            return new FixScope(root, null, null);
        if (!PathContainment.ScopeWithin(full, root))
            error = $"Path is outside the docs tree: {path}";
        else if (Directory.Exists(full))
            return new FixScope(root, null, full);
        else if (File.Exists(full))
            return new FixScope(root, full, null);
        else
            error = $"Path not found: {path}";
        return null;
    }

    private static List<DocFile>? SelectDocs(FixScope scope, List<DocFile> resolutionCorpus)
    {
        if (scope.FilePath == null)
        {
            if (scope.DirectoryPath == null)
                return resolutionCorpus;

            var directory = new PathContainment.ScopeSelection(scope.DirectoryPath);
            return resolutionCorpus.Where(doc => directory.Contains(doc.FilePath)).ToList();
        }

        var file = new PathContainment.ScopeSelection(scope.FilePath);
        var selected = resolutionCorpus.Where(doc => file.MatchesFile(doc.FilePath)).ToList();

        if (selected.Count == 1)
            return selected;

        ConsoleOutput.WriteError($"Could not find exactly one selected file '{scope.FilePath}' in corpus '{scope.CorpusRoot}'.");
        return null;
    }

    private static string GetKebabDestination(string filePath)
    {
        var fileName = PathUtils.ToKebabCase(Path.GetFileNameWithoutExtension(filePath)) + ".md";
        return Path.Combine(Path.GetDirectoryName(filePath)!, fileName);
    }

    private sealed record FixScope(string CorpusRoot, string? FilePath, string? DirectoryPath);
}
