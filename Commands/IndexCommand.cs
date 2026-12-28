namespace DynaDocs.Commands;

using System.CommandLine;
using DynaDocs.Serialization;
using DynaDocs.Services;
using DynaDocs.Utils;

public static class IndexCommand
{
    public static Command Create()
    {
        var pathArgument = new Argument<string?>("path")
        {
            DefaultValueFactory = _ => null,
            Description = "Path to docs folder"
        };

        var command = new Command("index", "Regenerate Index.md from doc structure");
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
            var basePath = ResolvePath(path);
            if (basePath == null)
            {
                ConsoleOutput.WriteError(DocsFolder.Problem(Environment.CurrentDirectory, "no index was written") ?? "Could not find docs folder.");
                return ExitCodes.ToolError;
            }

            var indexPath = Path.Combine(basePath, "index.md");
            if (StoredText.Read(indexPath) is { Exact: false } stored)
            {
                ConsoleOutput.WriteError($"{indexPath} was left as it was: it holds bytes that are not {stored.Encoding.WebName}. Save it as UTF-8 or move it away, then run 'dydo index' again.");
                return ExitCodes.ToolError;
            }

            Console.WriteLine("Generating index.md...");
            Console.WriteLine();

            var parser = new MarkdownParser();
            var config = string.IsNullOrEmpty(path) ? ConfigService.WithinRepositoryOf(Environment.CurrentDirectory) : new ConfigService();
            var scanner = new DocScanner(parser, config);
            var generator = new IndexGenerator();

            var docs = scanner.ScanDirectory(basePath);
            var content = generator.Generate(docs, basePath);

            File.WriteAllText(indexPath, content);

            var sections = new[] { "understand", "guides", "reference", "project" };
            Console.WriteLine("Scanned documentation sections:");
            foreach (var folder in sections)
            {
                var docsInHub = docs.Count(d => d.RelativePath.StartsWith(folder + "/", StringComparison.OrdinalIgnoreCase));
                var status = docsInHub > 0 ? $"({docsInHub} docs)" : "(not found)";
                Console.WriteLine($"  - {folder} {status}");
            }

            Console.WriteLine();
            ConsoleOutput.WriteSuccess($"Generated {indexPath}");

            return ExitCodes.Success;
        }
        catch (Exception ex)
        {
            ConsoleOutput.WriteError($"Error: {ex.Message}");
            return ExitCodes.ToolError;
        }
    }

    private static string? ResolvePath(string? path)
    {
        if (!string.IsNullOrEmpty(path))
        {
            if (Directory.Exists(path))
                return Path.GetFullPath(path);
            return null;
        }
        return DocsFolder.Find(Environment.CurrentDirectory) ?? DocsFolder.WithoutIndex(Environment.CurrentDirectory);
    }
}
