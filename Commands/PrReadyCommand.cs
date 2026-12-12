namespace DynaDocs.Commands;

using System.CommandLine;
using System.Text.RegularExpressions;
using DynaDocs.Services;
using DynaDocs.Services.Merge;
using DynaDocs.Utils;
using Markdig;
using Markdig.Syntax;

/// <summary>
/// <c>dydo pr-ready</c>: check a tree and optional PR body are fit to open or ready a PR from.
/// The guard shares the tree checks in <see cref="PrReadyCheck"/>; merge shares the review parser.
/// </summary>
public static partial class PrReadyCommand
{
    public static Command Create()
    {
        var pathArgument = new Argument<string?>("path")
        {
            Arity = ArgumentArity.ZeroOrOne,
            Description = "The tree to check (default: the current directory)"
        };
        var bodyOption = new Option<string?>("--body")
        {
            Description = "PR body file naming its ticket and holding the reviewer's PASS, or pending review with --opening"
        };
        var openingOption = new Option<bool>("--opening")
        {
            Description = "Check a PR for opening before independent review (requires --body with the pending line)"
        };

        var command = new Command("pr-ready",
            "Check the tree is clean, HEAD matches its upstream and the optional PR body is valid");
        command.Arguments.Add(pathArgument);
        var baseOption = new Option<string?>("--base")
        {
            Description = "Merge target for explained-code warnings (default: local origin/HEAD; nothing is fetched)"
        };
        command.Options.Add(bodyOption);
        command.Options.Add(openingOption);
        command.Options.Add(baseOption);
        command.SetAction(parseResult => Run(
            Path.GetFullPath(parseResult.GetValue(pathArgument) ?? Environment.CurrentDirectory),
            parseResult.GetValue(bodyOption), parseResult.GetValue(baseOption), parseResult.GetValue(openingOption)));
        return command;
    }

    private static int Run(string directory, string? bodyFile, string? baseRef, bool opening)
    {
        var problems = PrReadyCheck.TreeProblems(directory) ?? [$"{directory} is not inside a git work tree"];
        if (bodyFile != null)
            problems = [.. problems, .. BodyFileProblems(bodyFile, opening)];
        else if (opening)
            problems = [.. problems, "--opening requires --body <file>"];

        // The explained-code scan reads dydo.json; one it cannot parse makes the tree not ready.
        try
        {
            foreach (var warning in ExplainsCheck.Warnings(directory, baseRef))
                Console.Error.WriteLine($"warning: {warning}");
        }
        catch (InvalidDataException ex)
        {
            // The tree check may already have reported the same dydo.json.
            problems = [.. problems.Union([ex.Message])];
        }

        foreach (var problem in problems)
            Console.Error.WriteLine($"not ready: {problem}");
        if (problems.Count > 0)
            return ExitCodes.ValidationErrors;

        if (opening)
            Console.WriteLine($"ready to open: {directory} is clean, HEAD matches its upstream. Pending independent review.");
        else
            Console.WriteLine(bodyFile == null
                ? $"ready: {directory} is clean and HEAD matches its upstream"
                : $"ready: {directory} is clean, HEAD matches its upstream, and the body names its ticket and holds a PASS review");
        return ExitCodes.Success;
    }

    private static List<string> BodyFileProblems(string bodyFile, bool opening)
    {
        if (!File.Exists(bodyFile))
            return [$"body file {bodyFile} not found"];

        var body = File.ReadAllText(bodyFile);
        List<string> problems = [];
        if (!TicketKeyRegex().IsMatch(body))
            problems.Add("the body names no ticket key, such as DYD-123");
        if (opening)
        {
            if (!IsOpeningBody(body))
                problems.Add("use the /pr template with only 'Pending independent review.' under '## Independent review' before </details>");
        }
        else if (!IndependentReview.HasSection(body))
            problems.Add("the body has no '## Independent review' section");
        else if (!IndependentReview.Parse(body).Any(verdict => verdict is
                     { Pass: true, Rubric: "code" or "docs" or "merge", Candidate: not null }))
            problems.Add("the '## Independent review' section holds no reviewer 'PASS - rubric/type: ...' block with usable fields; "
                + "expected PASS - rubric/type: code; candidate <SHA>; base <SHA> "
                + "(code, docs or merge; 7–40 hex digits per SHA; base optional; optional candidate:/base: colons; hyphen, en dash or em dash after PASS)");
        return problems;
    }

    private static bool IsOpeningBody(string body)
    {
        const string start = "\n<details>\n<summary>For agents: summary, evidence, review</summary>\n\n## Summary";
        const string end = "\n## Independent review\n\nPending independent review.\n\n</details>";
        var text = body.Replace("\r\n", "\n").TrimEnd();
        var details = text.IndexOf(start, StringComparison.Ordinal);
        if (text.Contains('\r') || !text.StartsWith("**Door:** ", StringComparison.Ordinal)
            || details < 0
            || !text.EndsWith(end, StringComparison.Ordinal)
            || UnexpectedMarkerRegex().IsMatch(text[..details])
            || UnexpectedMarkerRegex().IsMatch(text[(details + start.Length)..^end.Length]))
            return false;

        var lines = text.Split('\n');
        var headings = Markdown.Parse(text).OfType<HeadingBlock>().Select(block => block.Line).ToArray();
        if (!headings.Select(i => lines[i]).SequenceEqual(["## Summary", "## Evidence", "## Blast Radius", "## Independent review"]))
            return false;

        for (var i = 1; i < headings.Length; i++)
            if (lines[(headings[i - 1] + 1)..headings[i]].All(string.IsNullOrWhiteSpace))
                return false;
        return true;
    }

    [GeneratedRegex(@"</?(?:details|summary)\b|^[ \t]*(?:#+[ \t]*Independent[ \t]+review\b|Pending independent review\.|(?:PASS|FAIL)[ \t]*[-–—])",
        RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UnexpectedMarkerRegex();

    [GeneratedRegex(@"\b[A-Z][A-Z0-9]*-\d+\b")]
    private static partial Regex TicketKeyRegex();
}
