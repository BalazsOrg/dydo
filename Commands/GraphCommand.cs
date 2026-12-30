namespace DynaDocs.Commands;

using System.CommandLine;
using DynaDocs.Services;
using DynaDocs.Utils;

public static class GraphCommand
{
    public static Command Create()
    {
        var fileArgument = new Argument<string>("file")
        {
            Description = "The doc file to analyze"
        };

        var incomingOption = new Option<bool>("--incoming")
        {
            Description = "Show docs that link TO this file (backlinks)"
        };

        var degreeOption = new Option<int>("--degree")
        {
            DefaultValueFactory = _ => 1,
            Description = "Show docs within n link-hops (default: 1)"
        };

        var rootOption = CreateRootOption();

        var command = new Command("graph", "Show graph connections for a documentation file");
        command.Arguments.Add(fileArgument);
        command.Options.Add(incomingOption);
        command.Options.Add(degreeOption);
        command.Options.Add(rootOption);

        command.SetAction(parseResult =>
        {
            var file = parseResult.GetValue(fileArgument)!;
            var incoming = parseResult.GetValue(incomingOption);
            var degree = parseResult.GetValue(degreeOption);
            var root = parseResult.GetValue(rootOption);
            return Execute(file, incoming, degree, root);
        });

        command.Subcommands.Add(CreateStatsCommand());

        return command;
    }

    private static Option<string?> CreateRootOption() => new("--root")
    {
        Description = "Use the dydo project containing this directory or file instead of the current one"
    };

    private static int Execute(string file, bool incoming, int degree, string? root)
    {
        try
        {
            var graph = CreateGraph(root, out var projectRoot);
            if (graph == null)
                return ExitCodes.ToolError;

            var targetPath = ResolveTargetFile(file, projectRoot!, graph.Documents, root == null);
            if (targetPath == null)
            {
                ConsoleOutput.WriteError($"File not found: {file}");
                return ExitCodes.ToolError;
            }

            var hasOutput = false;

            if (incoming)
            {
                GraphDisplayHandler.ShowIncoming(graph, targetPath, file);
                hasOutput = true;
            }

            if (degree > 0 && !incoming)
            {
                GraphDisplayHandler.ShowDegree(graph, targetPath, file, degree);
                hasOutput = true;
            }

            if (incoming && degree > 0)
            {
                GraphDisplayHandler.ShowCombined(graph, targetPath, degree);
            }

            if (!hasOutput)
            {
                Console.WriteLine("Use --incoming to see backlinks or --degree N to see connected docs");
            }

            return ExitCodes.Success;
        }
        catch (Exception ex)
        {
            ConsoleOutput.WriteError($"Error: {ex.Message}");
            return ExitCodes.ToolError;
        }
    }

    private static string? ResolveTargetFile(string file, string root, DocumentLookup docs, bool fromHere)
    {
        var input = PathUtils.DocumentPath(file);
        if (!input.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
            input += ".md";

        var local = Path.GetFullPath(input, root);
        if (fromHere) root = DocsFolder.ProjectDirectory(root);
        if (File.Exists(local))
            return docs.Find(PathUtils.DocumentPath(Path.GetRelativePath(docs.BasePath, local)))?.RelativePath;

        var prefix = PathUtils.DocumentPath(Path.GetRelativePath(root, docs.BasePath)) + "/";
        var projectPath = PathUtils.DocumentPath(Path.GetRelativePath(root, Path.GetFullPath(input, root)));
        if (docs.HasDocsPrefix(root, projectPath, prefix))
            return docs.Find(projectPath[prefix.Length..])?.RelativePath;

        // Check the origin before each parent traversal can erase the docs prefix.
        for (var up = input.IndexOf("/../", StringComparison.Ordinal); up >= 0;
             up = input.IndexOf("/../", up + 3, StringComparison.Ordinal))
        {
            if (up == 0) continue;
            var before = Path.GetFullPath(input[..up], root);
            var folder = PathUtils.DocumentPath(Path.GetRelativePath(root, before)) + "/";
            if (docs.HasDocsPrefix(root, folder, prefix)) return null;
        }

        var relative = PathUtils.DocumentPath(Path.GetRelativePath(docs.BasePath, Path.GetFullPath(input, docs.BasePath)));
        var match = docs.Find(relative);
        if (match != null || input.Contains('/')) return match?.RelativePath;

        return docs.FindByName(input)?.RelativePath;
    }

    private static Command CreateStatsCommand()
    {
        var topOption = new Option<int>("--top")
        {
            DefaultValueFactory = _ => 100,
            Description = "Number of documents to show (default: 100)"
        };

        var rootOption = CreateRootOption();

        var statsCommand = new Command("stats", "Show document link statistics ranked by incoming links");
        statsCommand.Options.Add(topOption);
        statsCommand.Options.Add(rootOption);

        statsCommand.SetAction(parseResult =>
        {
            var top = parseResult.GetValue(topOption);
            var root = parseResult.GetValue(rootOption);
            return ExecuteStats(top, root);
        });

        return statsCommand;
    }

    private static int ExecuteStats(int top, string? root)
    {
        try
        {
            var graph = CreateGraph(root, out _);
            if (graph == null)
                return ExitCodes.ToolError;

            GraphDisplayHandler.ShowStats(graph, top);

            return ExitCodes.Success;
        }
        catch (Exception ex)
        {
            ConsoleOutput.WriteError($"Error: {ex.Message}");
            return ExitCodes.ToolError;
        }
    }

    private static DocGraph? CreateGraph(string? root, out string? projectRoot)
    {
        projectRoot = PathUtils.ResolveCommandRoot(root);
        if (projectRoot == null)
            return null;

        var basePath = DocsFolder.Find(projectRoot);
        if (basePath == null)
        {
            ConsoleOutput.WriteError(DocsFolder.Problem(projectRoot, "there is no graph") ?? "Could not find docs folder. Ensure a 'docs' folder with index.md exists.");
            return null;
        }

        // The scanner already applies the project's agent workspace exclusion.
        var docs = new DocScanner(new MarkdownParser(), ConfigService.WithinRepositoryOf(projectRoot)).ScanDirectory(basePath);
        foreach (var doc in docs.Where(doc => doc.ParseError != null))
            Console.Error.WriteLine($"warning: {doc.RelativePath}: {doc.ParseError}");
        var graph = new DocGraph(new LinkResolver());
        graph.Build(docs, basePath);
        return graph;
    }
}
