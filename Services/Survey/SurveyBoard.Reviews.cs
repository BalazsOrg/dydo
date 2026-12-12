namespace DynaDocs.Services.Survey;

using System.Text.RegularExpressions;
using DynaDocs.Services.Map;
using DynaDocs.Services.Map.Contract;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

internal static partial class SurveyBoard
{
    private static readonly string[] ReviewScopes = ["Leaf evidence check", "Ticket review", "Feature / Milestone", "Inquisition"];
    private static readonly MarkdownPipeline RecordPipeline = new MarkdownPipelineBuilder().UsePreciseSourceLocation().Build();

    private static (ILookup<string, MapIssue> Open, Dictionary<string, string> Verdicts) ReviewsByWork(LinearBoardRead read)
    {
        var graph = read.Graph;
        var issues = graph.Issues.Concat(graph.External).ToDictionary(i => i.Id);
        var work = issues.Values.Where(i => !HasLabel(i, "Review"))
            .ToLookup(i => i.Identifier, StringComparer.OrdinalIgnoreCase);
        var links = graph.Relations.Select(r => (Review: r.To, Work: r.From))
            .Concat(graph.Relations.Where(r => r.Type == "related").Select(r => (Review: r.From, Work: r.To)))
            .ToLookup(pair => pair.Review, pair => issues[pair.Work]);
        var rounds = graph.Issues.Where(i => HasLabel(i, "Review"))
            .SelectMany(review => Candidates(review, links[review.Id], work, read.Details[review.Id].ParentLabels)).ToList();
        var open = rounds.Where(r => r.Certain && SurveyRules.IsOpen(r.Review))
            .ToLookup(r => r.WorkId, r => r.Review);
        var verdicts = rounds.Where(r => r.Review.State.Type == "completed")
            .GroupBy(r => r.WorkId).ToDictionary(g => g.Key, g => LatestVerdict(g, read));
        return (open, verdicts);
    }

    private static IEnumerable<Round> Candidates(
        MapIssue review, IEnumerable<MapIssue> links, ILookup<string, MapIssue> work, IReadOnlyList<MapLabel>? parentLabels)
    {
        if (parentLabels?.Any(l => l.Name.Equals("Review", StringComparison.OrdinalIgnoreCase)) == true)
            return [];

        var keys = TicketKey().Matches(review.Title).Select(m => m.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var named = keys.SelectMany(key => work[key]).ToList();
        var linked = links.Where(i => !HasLabel(i, "Review")).DistinctBy(i => i.Id).ToList();
        var targets = named.Count > 0 ? named : linked;
        var certain = targets.Count == 1 && targets[0].ParentId == review.ParentId &&
            (keys.Count == 0 || (keys.Count == 1 && named.Count == 1 && linked.Contains(named[0])));
        return targets.Select(i => new Round(i.Id, review, certain));
    }

    private static string LatestVerdict(IEnumerable<Round> rounds, LinearBoardRead read)
    {
        var latest = rounds.OrderByDescending(r => read.Details[r.Review.Id].Created).Take(2).ToList();
        var review = latest[0].Review;
        var details = read.Details[review.Id];
        if (!latest[0].Certain || (latest.Count == 2 && read.Details[latest[1].Review.Id].Created == details.Created))
            return "unknown (ambiguous round)";

        var scopes = review.Labels.Select(l => l.Name).Where(ReviewScopes.Contains).ToList();
        var verdict = scopes.Count == 1 ? RootVerdict(details, scopes[0]) : "unknown";
        return $"{verdict} {review.Identifier}";
    }

    private static string RootVerdict(LinearBoardRead.DetailsForIssue review, string scope)
    {
        var records = review.Comments.Where(c => !c.IsReply)
            .Select(c => (c.Created, Lines: RecordLines(c.Body)))
            .Select(c => (c.Created, c.Lines, Verdict: StructuredVerdict(c.Lines, scope)))
            .Where(record => record.Verdict is not null).Take(2).ToList();
        if (records.Count != 1)
            return "unknown";
        var record = records[0];
        var holder = RecordedHolder(review, record.Created);
        return holder is not null && HolderComment().Match(record.Lines[^1]).Groups[1].Value == holder.Url
            ? record.Verdict! : "unknown";
    }

    private static string[] RecordLines(string body)
    {
        var source = body.TrimEnd().ReplaceLineEndings("\n");
        var lines = source.Split('\n', StringSplitOptions.TrimEntries);
        var prose = Markdown.Parse(source, RecordPipeline).Descendants<LeafBlock>()
            .Where(block => block.Inline is not null && !Quoted(block))
            .SelectMany(block => block.Inline!.Descendants())
            .Where(node => node is LiteralInline or AutolinkInline)
            .Select(node => node.Line).ToHashSet();

        // Keep the final line in place so an example cannot expose an earlier signature.
        if (!prose.Contains(lines.Length - 1))
            lines[^1] = "";
        return lines.Where((_, index) => prose.Contains(index) || index == lines.Length - 1).ToArray();
    }

    private static bool Quoted(Block block)
    {
        for (var parent = block.Parent; parent is not null; parent = parent.Parent)
            if (parent is QuoteBlock)
                return true;
        return false;
    }

    private static string? StructuredVerdict(string[] lines, string scope)
    {
        var first = lines.FirstOrDefault(line => (!line.StartsWith('#') || VerdictHeading().IsMatch(line))
            && DeclaredScope(line) is null);
        if (first is null)
            return null;
        var heading = VerdictHeading().Match(first);
        if (!heading.Success)
            return null;
        var fields = first[heading.Length..].Split('·', '—', '–', '-', ';', ',');
        var scopes = lines.Concat(fields).Select(DeclaredScope).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!scopes.SetEquals([scope]))
            return null;
        var blocker = HasBlocker(lines);
        var passes = lines.Count(line => PassLine().IsMatch(line));
        return heading.Groups[1].Value switch
        {
            "FAIL" when blocker && passes == 0 => "FAIL",
            "PASS" when !blocker && passes == 1 => "PASS",
            _ => null,
        };
    }

    private static string? DeclaredScope(string line)
    {
        var text = line.TrimStart('#').Replace("**", "", StringComparison.Ordinal).Trim();
        if (text.StartsWith("Scope:", StringComparison.OrdinalIgnoreCase))
            return text["Scope:".Length..].Trim();
        if (text.StartsWith("Independent ", StringComparison.OrdinalIgnoreCase))
            text = text["Independent ".Length..].TrimStart();
        return ReviewScopes.FirstOrDefault(name => text.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    private static bool HasBlocker(string[] lines)
    {
        for (var i = 0; i < lines.Length; i++)
        {
            if (Blocker().IsMatch(lines[i]))
                return true;
            if (i + 1 < lines.Length && BlockersHeading().IsMatch(lines[i]) && Finding().IsMatch(lines[i + 1]))
                return true;
        }
        return false;
    }

    [GeneratedRegex(@"^(?:#{1,6}[ \t]+)?(?:\*\*)?(?:Verdict:[ \t]*(?:\*\*)?[ \t]*)?(PASS|FAIL)(?:\*\*)?(?:$|[ \t]*[-–—·:,.])")]
    private static partial Regex VerdictHeading();

    [GeneratedRegex(@"^(?:#{1,6}\s+)?(?:\*\*)?Blockers:?(?:\*\*)?:?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BlockersHeading();

    [GeneratedRegex(@"^(?:\d+[.)]|[-*+])\s+\S")]
    private static partial Regex Finding();

    [GeneratedRegex(@"^(?:[-*#\d. \t]+)?[Bb]locker\b")]
    private static partial Regex Blocker();

    [GeneratedRegex(@"^PASS [-–—] rubric/type: (?:code|docs|merge); candidate [a-fA-F0-9]{40}; base [a-fA-F0-9]{40}$")]
    private static partial Regex PassLine();

    private sealed record Round(string WorkId, MapIssue Review, bool Certain);
}
