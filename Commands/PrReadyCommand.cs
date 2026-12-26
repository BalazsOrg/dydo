namespace DynaDocs.Commands;

using System.CommandLine;
using System.Text.RegularExpressions;
using DynaDocs.Services;
using DynaDocs.Services.Merge;
using DynaDocs.Utils;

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
            Description = "PR body file that must name its ticket and hold the reviewer's PASS block"
        };
        var openingOption = new Option<bool>("--opening")
        {
            Description = "Check a PR to open before its review: the --body file must hold the line 'Pending independent review.' instead of a PASS"
        };

        var command = new Command("pr-ready",
            "Check a PR can be opened: clean tree, HEAD equal to its upstream, changed files within the token limit, and with --body a ticket key and PASS review, or with --opening a pending one");
        command.Arguments.Add(pathArgument);
        var baseOption = new Option<string?>("--base")
        {
            Description = "Merge target for explained-code warnings and the token-limit gate (default: local origin/HEAD; nothing is fetched)"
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
        var tree = PrReadyCheck.TreeProblems(directory);
        var problems = tree ?? [$"{directory} is not inside a git work tree"];
        if (bodyFile != null)
            problems = [.. problems, .. BodyFileProblems(bodyFile, opening)];
        else if (opening)
            problems = [.. problems, "--opening needs --body <file>, the PR body to check"];

        // The explained-code scan and the token-limit gate read dydo.json, and the gate asks git; one they
        // cannot parse, or a git that gives no answer, makes the tree not ready.
        try
        {
            foreach (var warning in ExplainsCheck.Warnings(directory, baseRef))
                Console.Error.WriteLine($"warning: {warning}");
            if (tree != null)
                problems = [.. problems, .. TokenLimitGate.Changed(directory, baseRef).Problems()];
        }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException)
        {
            // The tree check may already have reported the same dydo.json or git.
            problems = [.. problems.Union([ex.Message])];
        }

        foreach (var problem in problems)
            Console.Error.WriteLine($"not ready: {problem}");
        if (problems.Count > 0)
            return ExitCodes.ValidationErrors;

        if (opening)
        {
            Console.WriteLine($"ready to open: {directory} is clean, HEAD matches its upstream, and the body names its ticket; independent review is pending");
            return ExitCodes.Success;
        }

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
            if (IndependentReview.PendingProblem(body) is { } problem)
                problems.Add(problem);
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

    [GeneratedRegex(@"\b[A-Z][A-Z0-9]*-\d+\b")]
    private static partial Regex TicketKeyRegex();
}
