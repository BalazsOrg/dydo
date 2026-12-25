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
            Description = "PR body file that must name its ticket and hold the reviewer's PASS block (with --opening, the pending line instead)"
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
            problems = [.. problems, .. BodyFileProblems(directory, bodyFile, opening)];
        else if (opening)
            problems = [.. problems, "--opening needs --body <file>, the PR body to check"];

        // The explained-code scan and the token-limit gate read dydo.json, and the gate asks git; one they
        // cannot read or parse, or a git that gives no answer, makes the tree not ready.
        try
        {
            foreach (var warning in ExplainsCheck.Warnings(directory, baseRef))
                Console.Error.WriteLine($"warning: {warning}");
            if (tree != null)
            {
                var gate = TokenLimitGate.Changed(directory, baseRef);
                foreach (var warning in gate.Limit.Warnings)
                    Console.Error.WriteLine($"warning: {warning}");
                problems = [.. problems, .. gate.Problems()];
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or InvalidOperationException or IOException or UnauthorizedAccessException)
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

    private const string ExpectedPass = "expected PASS - rubric/type: code; candidate <SHA>; base <SHA>; review <Review ticket link> "
        + "(code, docs or merge; 7–40 hex digits per SHA; base optional; optional candidate:/base: colons; hyphen, en dash or em dash after PASS)";

    private static List<string> BodyFileProblems(string directory, string bodyFile, bool opening)
    {
        if (!File.Exists(bodyFile))
            return [$"body file {bodyFile} not found"];

        var body = File.ReadAllText(bodyFile);
        List<string> problems = [];
        if (!TicketKeyRegex().IsMatch(opening ? body : IndependentReview.WithoutReviewFields(body)))
            problems.Add("the body names no ticket key, such as DYD-123"
                + (TicketKeyRegex().IsMatch(body) ? "; one in a review line's 'review' field names the Review" : ""));
        if (opening)
        {
            if (IndependentReview.PendingProblem(body) is { } pending)
                problems.Add(pending);
        }
        else if (!IndependentReview.HasSection(body))
            problems.Add("the body has no '## Independent review' section");
        else if (PassProblem(directory, IndependentReview.Parse(body)) is { } problem)
            problems.Add($"{problem}; {ExpectedPass}");
        return problems;
    }

    // Merge takes a commit only when each usable PASS line for it names one Review ticket. It starts at the head, and goes on to an
    // earlier commit only when no line names the head.
    private static string? PassProblem(string directory, List<ReviewVerdict> verdicts)
    {
        var passes = verdicts.Where(verdict => verdict is { Pass: true, Rubric: "code" or "docs" or "merge", Candidate: not null }).ToList();
        if (passes.Count == 0)
            return "the '## Independent review' section holds no reviewer 'PASS - rubric/type: ...' block with usable fields";
        var unnamed = passes.Where(pass => pass.Reviews is not [_]).ToList();
        var head = GitRunner.Run(directory, "rev-parse", "HEAD").Text.Trim();
        var refused = unnamed.Find(pass => head.StartsWith(pass.Candidate!, StringComparison.Ordinal))
            ?? (passes.Exists(pass => !unnamed.Exists(other => SameCommit(other.Candidate!, pass.Candidate!))) ? null : unnamed[0]);
        return refused == null ? null : $"the PASS for {refused.Candidate} does not name one Review ticket";
    }

    // One SHA may be written shorter than the other.
    private static bool SameCommit(string one, string other) =>
        one.StartsWith(other, StringComparison.Ordinal) || other.StartsWith(one, StringComparison.Ordinal);

    [GeneratedRegex(@"\b[A-Z][A-Z0-9]*-\d+\b")]
    private static partial Regex TicketKeyRegex();
}
