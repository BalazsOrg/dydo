namespace DynaDocs.Services.Survey;

using System.Text;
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

        var linked = links.Where(i => !HasLabel(i, "Review")).DistinctBy(i => i.Id).ToList();
        var keys = TicketKey().Matches(review.Title).Select(m => m.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var subject = ReviewSubject().Match(review.Title).Groups[1].Value;
        var named = work[subject].ToList();
        var agreed = named.Count == 1 && linked.Contains(named[0]) && linked.Count(i => keys.Contains(i.Identifier)) == 1;
        if (agreed)
            return [new Round(named[0].Id, review, named[0].ParentId == review.ParentId)];

        var certain = keys.Count == 0 && linked.Count == 1 && linked[0].ParentId == review.ParentId;
        return linked.UnionBy(named, i => i.Id).Select(i => new Round(i.Id, review, certain));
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
            .Select(c => (c.Created, Record: ReadRecord(c.Body)))
            .Select(c => (c.Created, c.Record.Signature, Verdict: StructuredVerdict(c.Record, scope)))
            .Where(record => record.Verdict is not null).Take(2).ToList();
        if (records.Count != 1)
            return "unknown";
        var record = records[0];
        var holder = RecordedHolder(review, record.Created);
        return holder is not null && record.Signature == holder.Url
            ? record.Verdict! : "unknown";
    }

    private static ReviewRecord ReadRecord(string body)
    {
        var source = body.TrimEnd().ReplaceLineEndings("\n");
        var lines = new StringBuilder?[source.Count(c => c == '\n') + 1];
        var document = Markdown.Parse(source, RecordPipeline);
        LinkInline? finalLink = null;
        foreach (var block in document.Descendants<LeafBlock>())
        {
            if (block.Inline is null || block.Parent is not (MarkdownDocument or ListItemBlock { Parent.Parent: MarkdownDocument }))
                continue;
            foreach (var node in block.Inline.Descendants())
            {
                if (node is LinkInline link && node.Line == lines.Length - 1)
                    finalLink = link;
                AppendProse(source, lines, block, node);
            }
        }

        var text = lines.Select(line => line?.ToString().Trim() ?? "").ToArray();
        var signature = SignatureUrl(source, text[^1], finalLink);
        if (signature is not null)
            text[^1] = "";
        var items = document.OfType<ListBlock>().SelectMany(list => list.OfType<ListItemBlock>())
            .Select(item => item.Line).ToHashSet();
        var prose = text.Where(line => line.Any(c => c != '\uFFFC' && !char.IsWhiteSpace(c))).ToArray();
        return new ReviewRecord(prose, signature, HasBlocker(text, items));
    }

    private static string? SignatureUrl(string source, string visible, LinkInline? link)
    {
        var last = source[(source.LastIndexOf('\n') + 1)..].Trim();
        if (link is null)
        {
            var plain = PlainHolder().Match(last);
            return visible == last && plain.Success ? plain.Groups["url"].Value : null;
        }

        if (link.IsImage || !string.IsNullOrEmpty(link.Title) || link.Url is null ||
            link.FirstChild is not LiteralInline label || label != link.LastChild ||
            !visible.StartsWith("T3 · ", StringComparison.Ordinal) || visible != label.Content.ToString() ||
            !ThreadUrl().IsMatch(link.Url) || source.Substring(link.Span.Start, link.Span.Length) != last)
            return null;
        return link.Url;
    }

    private static void AppendProse(string source, StringBuilder?[] lines, LeafBlock block, MarkdownObject node)
    {
        // Keep a gap on each side of inline code so adjacent fragments cannot form a record field.
        var text = node switch
        {
            LiteralInline literal => literal.Content.ToString(),
            AutolinkInline auto => $"<{auto.Url}>",
            CodeInline => "\uFFFC",
            _ => null,
        };
        if (text is null)
            return;
        var line = lines[node.Line] ??= new StringBuilder(LinePrefix(block, node.Line));
        line.Append(text);
        if (node is CodeInline)
        {
            var end = node.Line + source.AsSpan(node.Span.Start, node.Span.Length).Count('\n');
            if (end != node.Line)
                (lines[end] ??= new StringBuilder()).Append(text);
        }
    }

    private static string LinePrefix(LeafBlock block, int line)
    {
        if (block is HeadingBlock && block.Line == line)
            return "# ";
        return block.Parent is ListItemBlock item && item.Line == line ? "- " : "";
    }

    private static string? StructuredVerdict(ReviewRecord record, string scope)
    {
        var lines = record.Lines;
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
        var passes = lines.Count(line => PassLine().IsMatch(line));
        return heading.Groups[1].Value switch
        {
            "FAIL" when record.HasBlocker && passes == 0 => "FAIL",
            "PASS" when !record.HasBlocker && passes == 1 => "PASS",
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

    private static bool HasBlocker(string[] lines, HashSet<int> items)
    {
        var section = RecordSection.Verdict;
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            if (BlockersHeading().IsMatch(line))
                section = RecordSection.Blockers;
            else if (VerdictHeading().IsMatch(line))
                section = RecordSection.Verdict;
            else if (section != RecordSection.Other && HasFinding(line, section == RecordSection.Blockers && items.Contains(i)))
                return true;
            else if (line.StartsWith('#') || OtherSection().IsMatch(line))
                section = RecordSection.Other;
        }
        return false;
    }

    private static bool HasFinding(string line, bool listItem)
    {
        var match = Blocker().Match(line);
        if (!match.Success && listItem)
            match = Finding().Match(line);
        var text = match.Groups[1].Value.Trim().TrimEnd('.');
        return text.Any(char.IsLetter) && !Absence().IsMatch(text);
    }

    [GeneratedRegex(@"^(?:#{1,6}[ \t]+)?(?:\*\*)?(?:Verdict:[ \t]*(?:\*\*)?[ \t]*)?(PASS|FAIL)(?:\*\*)?(?:$|[ \t]*[-–—·:,.])")]
    private static partial Regex VerdictHeading();

    [GeneratedRegex(@"^\s*(?:review\b\s*(?:(?:r|round\s+)\d+\s*)?(?:[:·–—-]|of\b|for\b)?\s*)?\b([A-Z][A-Z0-9]*-\d+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReviewSubject();

    [GeneratedRegex(@"^(?:#{1,6}\s+)?Blockers?:?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BlockersHeading();

    [GeneratedRegex(@"^(?:shoulds?|nits?):?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OtherSection();

    [GeneratedRegex(@"^(?:none|nothing|n/?a|not applicable|tbd|todo|(?:no|zero|0)\s+(?:blocking\s+)?(?:blockers?|findings?|issues?))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Absence();

    [GeneratedRegex(@"^[-*+]\s+(.+)$")]
    private static partial Regex Finding();

    [GeneratedRegex(@"^(?:[-*#\d. \t]+)?[Bb]locker\b[\s:·–—-]*(.*)$")]
    private static partial Regex Blocker();

    [GeneratedRegex(@"^PASS [-–—] rubric/type: (?:code|docs|merge); candidate [a-fA-F0-9]{40}; base [a-fA-F0-9]{40}$")]
    private static partial Regex PassLine();

    private sealed record Round(string WorkId, MapIssue Review, bool Certain);

    private sealed record ReviewRecord(string[] Lines, string? Signature, bool HasBlocker);

    private enum RecordSection { Verdict, Blockers, Other }
}
