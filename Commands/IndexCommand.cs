namespace DynaDocs.Commands;

using System.CommandLine;
using DynaDocs.Models;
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

            DocsFolder.RequireWritableRoot(basePath);
            var scanner = new DocScanner(new MarkdownParser(), ConfigService.WithinRepositoryOf(Environment.CurrentDirectory));
            var indexPath = Path.Combine(basePath, "index.md");
            if (scanner.Excluded(basePath, indexPath) || new FileInfo(indexPath).LinkTarget != null)
                throw new InvalidDataException($"Refusing excluded or linked index: {indexPath}");
            var previous = StoredText.Read(indexPath);
            if (previous is { Exact: false } stored)
            {
                ConsoleOutput.WriteError($"{indexPath} was left as it was: it holds bytes that are not {stored.Encoding.WebName}. "
                    + "Make a backup copy, then save the file as UTF-8 in place or restore it at the same path. "
                    + "Repeat the original index command from the same directory with the same arguments.");
                return ExitCodes.ToolError;
            }

            Console.WriteLine("Generating index.md...");
            Console.WriteLine();

            var generator = new IndexGenerator();

            var docs = scanner.ScanDirectory(basePath);
            var content = generator.Generate(docs, basePath);

            var generated = Stamp(content);
            if (previous != null && previous.Text != content && !IsGenerated(previous.Text) && !IndexGenerator.IsLegacyIndex(previous.Text))
            {
                ReportNavigation(indexPath, content, docs, basePath);
                return ExitCodes.ToolError;
            }
            if (previous?.Text != generated)
                StoredText.Replace(indexPath, previous, generated);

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

    private static void ReportNavigation(string indexPath, string content, List<DocFile> docs, string basePath)
    {
        var index = new DocumentLookup(docs, basePath).Find("index.md");
        if (index == null || index.ParseError != null)
        {
            ConsoleOutput.WriteError($"Kept {indexPath}. Could not read its navigation.");
            return;
        }

        var resolver = new LinkResolver();
        DocFile? Destination(LinkInfo link) => resolver.ResolveDocument(index, link, docs, basePath);
        var linked = index.Links.Where(link => link.Type == LinkType.Markdown && !Path.IsPathRooted(link.Target))
            .Select(Destination).OfType<DocFile>().ToHashSet();
        var missing = LinkExtractor.Extract(content).Where(link => !linked.Contains(Destination(link)!)).ToList();
        if (missing.Count == 0)
        {
            ConsoleOutput.WriteError($"Kept {indexPath}. No missing navigation links.");
            return;
        }
        ConsoleOutput.WriteError($"Kept {indexPath}. Ask the owner to review the navigation.");
        foreach (var link in missing)
            ConsoleOutput.WriteError($"Suggested addition: {link.RawText}");
    }

    private const string Marker = "<!-- dydo index ";

    private static string Stamp(string body) =>
        body + Marker + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(body.ReplaceLineEndings("\n")))) + " -->\n";

    private static bool IsGenerated(string text)
    {
        var marker = text.LastIndexOf(Marker, StringComparison.Ordinal);
        return marker >= 0 && text.ReplaceLineEndings("\n") == Stamp(text[..marker].ReplaceLineEndings("\n"));
    }

    private static string? ResolvePath(string? path)
    {
        var start = Environment.CurrentDirectory;
        var root = DocsFolder.Find(start) ?? DocsFolder.WithoutIndex(start);
        if (root != null && !string.IsNullOrEmpty(path) && !PathContainment.Same(root, path))
            throw new InvalidDataException($"Index path must be the project's docs folder {root}: {path}");
        return root;
    }
}
