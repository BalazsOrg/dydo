namespace DynaDocs.Commands;

using System.CommandLine;
using System.Text;
using System.Text.Json;
using DynaDocs.Services;
using DynaDocs.Utils;

/// <summary>
/// <c>dydo token-limit</c>: the token-limit rule of DR 069 on its own, for the static gate and any
/// stage without a PR. With <c>--base</c> it gates the files changed against that target and fails on
/// one over the limit, a bad ignore entry, or a target it cannot compare with. Without it, it reports
/// the whole tree, advisory, and exits 0. <c>--json</c> prints one object the gate's collector reads.
/// </summary>
public static class TokenLimitCommand
{
    public static Command Create()
    {
        var pathArgument = new Argument<string?>("path")
        {
            Arity = ArgumentArity.ZeroOrOne,
            Description = "The tree to check (default: the current directory)"
        };
        var baseOption = new Option<string?>("--base")
        {
            Description = "Merge target to gate changed files against; without it the whole tree is reported, advisory"
        };
        var jsonOption = new Option<bool>("--json") { Description = "Print one JSON object instead of text" };

        var command = new Command("token-limit",
            "Check files against the token limit (5k tokens, bytes ÷ 4): changed files against --base, or the whole tree, advisory");
        command.Arguments.Add(pathArgument);
        command.Options.Add(baseOption);
        command.Options.Add(jsonOption);
        command.SetAction(parseResult => Run(
            Path.GetFullPath(parseResult.GetValue(pathArgument) ?? Environment.CurrentDirectory),
            parseResult.GetValue(baseOption), parseResult.GetValue(jsonOption)));
        return command;
    }

    private static int Run(string directory, string? baseRef, bool json)
    {
        TokenLimitReport report;
        try
        {
            report = baseRef == null ? TokenLimitGate.WholeTree(directory) : TokenLimitGate.Changed(directory, baseRef);
        }
        catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"token-limit: {ex.Message}");
            return ExitCodes.ToolError;
        }

        foreach (var warning in report.Limit.Warnings)
            Console.Error.WriteLine($"warning: {warning}");

        var problems = report.Problems();
        if (json)
            Console.WriteLine(Json(report));
        else
            WriteText(report, problems);
        return problems.Count > 0 ? ExitCodes.ValidationErrors : ExitCodes.Success;
    }

    private static void WriteText(TokenLimitReport report, List<string> problems)
    {
        if (report.Scope == "tree")
        {
            if (report.ListingError is { } error)
                Console.WriteLine($"advisory: whole-tree report unavailable: {error}");
            else
                Console.WriteLine($"advisory: no --base, so the whole tree is reported, not gated: {report.OverLimit.Count} files over the {report.Limit.Tokens}-token limit");
            foreach (var file in report.OverLimit)
                Console.WriteLine($"  {file.Path}: {file.Tokens} tokens");
            foreach (var problem in report.Limit.Problems)
                Console.WriteLine($"  {problem}");
            return;
        }

        foreach (var problem in problems)
            Console.Error.WriteLine($"token-limit: {problem}");
        if (problems.Count == 0)
            Console.WriteLine($"within limit: no file changed against {report.Base} is over {report.Limit.Tokens} tokens");
    }

    private static string Json(TokenLimitReport report)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteString("scope", report.Scope);
            if (report.Scope == "tree")
            {
                json.WriteBoolean("available", report.ListingError == null);
                json.WriteString("error", report.ListingError);
            }
            json.WriteString("base", report.Base);
            json.WriteNumber("limit", report.Limit.Tokens);
            json.WriteString("ignoreFile", report.Limit.IgnoreFile);
            json.WriteStartArray("overLimit");
            foreach (var file in report.OverLimit)
            {
                json.WriteStartObject();
                json.WriteString("path", file.Path);
                json.WriteNumber("tokens", file.Tokens);
                json.WriteEndObject();
            }
            json.WriteEndArray();
            json.WriteStartArray("problems");
            foreach (var problem in report.Limit.Problems)
                json.WriteStringValue(problem);
            json.WriteEndArray();
            json.WriteString("baseError", report.BaseError);
            json.WriteEndObject();
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
