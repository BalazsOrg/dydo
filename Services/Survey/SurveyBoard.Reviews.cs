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
    private const char InlineGap = '\uFFFC';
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
        var source = body.TrimEnd().Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        var raw = source.Split('\n');
        var lines = new StringBuilder?[raw.Length];
        var kinds = new LineKind[lines.Length];
        var document = Markdown.Parse(source, RecordPipeline);
        var links = new LinkInline?[lines.Length];
        foreach (var block in document.Descendants<LeafBlock>())
        {
            if (block.Parent is not (MarkdownDocument or ListItemBlock { Parent.Parent: MarkdownDocument }))
                continue;
            if (block is HeadingBlock)
            {
                kinds[block.Line] = KindOf(block, block.Line);
                lines[block.Line] = HeadingText(block.Inline);
                continue;
            }
            if (block.Inline is null)
                continue;
            foreach (var node in RecordInlines(block.Inline))
            {
                kinds[node.Line] = KindOf(block, node.Line);
                if (node is LinkInline link)
                    links[node.Line] = link;
                AppendProse(source, lines, node);
            }
        }

        var text = lines.Select(line => line?.ToString().Trim() ?? "").ToArray();
        var signatures = text.Select((line, i) => SignatureUrl(source, raw[i], line, links[i], kinds[i])).ToArray();
        var signature = signatures.Count(url => url is not null) == 1 ? signatures[^1] : null;
        var prose = text.Select((line, i) => new RecordLine(line, kinds[i]))
            .Where((_, i) => signatures[i] is null)
            .Where(line => line.IsHeading || line.Text.Any(c => c != InlineGap && !char.IsWhiteSpace(c))).ToArray();
        return new ReviewRecord(prose, signature);
    }

    private static LineKind KindOf(LeafBlock block, int line)
    {
        if (block.Parent is ListItemBlock item)
            return item.Line == line ? LineKind.Item : LineKind.Continuation;
        return block is HeadingBlock ? LineKind.Heading : LineKind.Paragraph;
    }

    private static IEnumerable<Inline> RecordInlines(ContainerInline container)
    {
        for (var node = container.FirstChild; node is not null; node = node.NextSibling)
        {
            yield return node;
            if (node is ContainerInline child and not LinkInline { IsImage: true })
                foreach (var inner in RecordInlines(child))
                    yield return inner;
        }
    }

    private static string? SignatureUrl(string source, string raw, string visible, LinkInline? link, LineKind kind)
    {
        var unindentedAfterList = kind == LineKind.Continuation && raw.Length > 0 && !char.IsWhiteSpace(raw[0]);
        if (kind != LineKind.Paragraph && !unindentedAfterList)
            return null;
        raw = raw.Trim();
        if (link is null)
        {
            var plain = PlainHolder().Match(raw);
            return visible == raw && plain.Success ? plain.Groups["url"].Value : null;
        }

        if (link.IsImage || !string.IsNullOrEmpty(link.Title) || link.Url is null ||
            !visible.StartsWith("T3 · ", StringComparison.Ordinal) ||
            RecordInlines(link).Any(node => node is not (LiteralInline or HtmlEntityInline)) ||
            !ThreadUrl().IsMatch(link.Url) || source.Substring(link.Span.Start, link.Span.Length) != raw)
            return null;
        return link.Url;
    }

    private static StringBuilder HeadingText(ContainerInline? content)
    {
        var heading = new StringBuilder();
        if (content is not null)
            foreach (var node in RecordInlines(content))
                heading.Append(node is LineBreakInline ? " " : InlineText(node));
        return heading.Replace('\n', ' ');
    }

    private static string? InlineText(Inline node) => node switch
    {
        LiteralInline literal => literal.Content.ToString(),
        HtmlEntityInline entity => entity.Transcoded.ToString(),
        AutolinkInline auto => $"<{auto.Url}>",
        CodeInline or HtmlInline or LinkInline { IsImage: true } => InlineGap.ToString(),
        _ => null,
    };

    private static void AppendProse(string source, StringBuilder?[] lines, Inline node)
    {
        var text = InlineText(node);
        if (text is null)
            return;
        var line = lines[node.Line] ??= new StringBuilder();
        line.Append(text);
        if (text is [InlineGap])
        {
            var end = node.Line + source.AsSpan(node.Span.Start, node.Span.Length).Count('\n');
            if (end != node.Line)
                (lines[end] ??= new StringBuilder()).Append(text);
        }
    }

    private static string? StructuredVerdict(ReviewRecord record, string scope)
    {
        var start = Array.FindIndex(record.Lines, line => line.IsItem ||
            ((!line.IsHeading || VerdictHeading().IsMatch(line.Text)) && DeclaredScope(line.Text) is null));
        if (start < 0 || record.Lines[start].IsItem)
            return null;
        var first = record.Lines[start];
        var heading = VerdictHeading().Match(first.Text);
        if (!heading.Success)
            return null;
        var body = record.Lines.Skip(start + 1).Where(line => !line.IsPin).ToArray();
        if (body.Any(line => !line.IsItem && VerdictHeading().IsMatch(line.Text)))
            return "unknown";
        var lines = record.Lines.Where(line => !line.IsItem).ToArray();
        var fields = first.Text[heading.Length..].Split('·', '—', '–', '-', ';', ',');
        var scopes = lines.Select(line => line.Text).Concat(fields).Select(DeclaredScope).OfType<string>().ToArray();
        if (scopes.Length != 1 || !scopes[0].Equals(scope, StringComparison.OrdinalIgnoreCase))
            return "unknown";
        var passes = lines.Count(line => line.IsPin);
        var hasBlocker = HasBlocker(body);
        return heading.Groups[1].Value switch
        {
            "FAIL" when hasBlocker && passes == 0 => "FAIL",
            "PASS" when !hasBlocker && passes == 1 => "PASS",
            _ => "unknown",
        };
    }

    private static string? DeclaredScope(string line)
    {
        var text = line.Trim();
        if (text.StartsWith("Scope:", StringComparison.OrdinalIgnoreCase))
            return text["Scope:".Length..].Trim();
        if (text.StartsWith("Independent ", StringComparison.OrdinalIgnoreCase))
            text = text["Independent ".Length..].TrimStart();
        return ReviewScopes.FirstOrDefault(name => text.Equals(name, StringComparison.OrdinalIgnoreCase));
    }

    private static bool HasBlocker(RecordLine[] lines)
    {
        var section = RecordSection.Explicit;
        foreach (var line in lines)
        {
            if (line.Kind == LineKind.Continuation)
                continue;
            if (!line.IsItem && BlockersHeading().IsMatch(line.Text))
                section = RecordSection.Blockers;
            else if (!line.IsItem && FindingsHeading().IsMatch(line.Text))
                section = RecordSection.Explicit;
            else if (section != RecordSection.Other && HasFinding(line.Text, section == RecordSection.Blockers && line.IsItem))
                return true;
            else if (line.IsHeading || (!line.IsItem && OtherSection().IsMatch(line.Text)))
                section = RecordSection.Other;
        }
        return false;
    }

    private static bool HasFinding(string line, bool listItem)
    {
        var match = BlockerPrefix().Match(line);
        if (!match.Success && !listItem)
            return false;
        var text = line[match.Length..].Replace(InlineGap, ' ');
        return text.Any(char.IsLetter) && !Absence().IsMatch(text);
    }

    [GeneratedRegex(@"^(?:Verdict:[ \t]*)?(PASS|FAIL)(?:$|[ \t]*[-–—·:,.])")]
    private static partial Regex VerdictHeading();

    [GeneratedRegex(@"^\s*(?:review\b\s*(?:(?:r|round\s+)\d+\s*)?(?:[:·–—-]|of\b|for\b)?\s*)?\b([A-Z][A-Z0-9]*-\d+)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReviewSubject();

    [GeneratedRegex(@"^Blockers?:?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BlockersHeading();

    [GeneratedRegex(@"^(?:(?:round|review)\s+)?findings?:?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FindingsHeading();

    [GeneratedRegex(@"^(?:shoulds?|nits?):?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OtherSection();

    [GeneratedRegex("""
        \A [\s\p{P}]*
        (?:
            n/?a | not\s+applicable | tbd | todo
          |
            (?: none | nothing | (?:no|zero|0)\s+(?:blocking\s+)?(?:blockers?|findings?|issues?) )
            (?: [\s\p{P}]+ (?: (?:(?:was|were)\s+)?(?:found|identified|reported) | to\s+report | remain(?:s|ing)? ) )?
            (?: [\s\p{P}]+ (?:at|in|for)\s+this\s+(?:scope|round|review) )?
        )
        [\s\p{P}]* \z
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex Absence();

    [GeneratedRegex(@"^[Bb]locker(?:[\s:·–—-]+|\z)")]
    private static partial Regex BlockerPrefix();

    [GeneratedRegex(@"^PASS [-–—] rubric/type: (?:code|docs|merge); candidate [a-fA-F0-9]{40}; base [a-fA-F0-9]{40}$")]
    private static partial Regex PassLine();

    private sealed record Round(string WorkId, MapIssue Review, bool Certain);

    private enum LineKind { Paragraph, Heading, Item, Continuation }

    private sealed record RecordLine(string Text, LineKind Kind)
    {
        public bool IsHeading => Kind == LineKind.Heading;
        public bool IsItem => Kind is LineKind.Item or LineKind.Continuation;
        public bool IsPin => Kind == LineKind.Paragraph && PassLine().IsMatch(Text);
    }

    private sealed record ReviewRecord(RecordLine[] Lines, string? Signature);

    private enum RecordSection { Explicit, Blockers, Other }
}
