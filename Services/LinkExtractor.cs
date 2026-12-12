namespace DynaDocs.Services;

using System.Text.RegularExpressions;
using DynaDocs.Models;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

internal static partial class LinkExtractor
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UsePreciseSourceLocation().Build();

    public static List<LinkInfo> Extract(string content)
    {
        var links = new List<LinkInfo>();
        var body = FrontmatterExtractor.MarkdownBody(content);
        // Markdig replaces NUL. Keep the invalid path for the broken-link diagnostic.
        var markdown = body.Replace("\0", "%00", StringComparison.Ordinal);
        var document = Markdown.Parse(markdown, Pipeline);
        var destinations = document.Descendants<LinkInline>().ToLookup(link => link.Line);
        // Code spans need the original character positions, even on a line containing a NUL.
        var source = markdown == body ? document : Markdown.Parse(body, Pipeline);
        var code = new Queue<SourceSpan>(source.Descendants<CodeInline>().Select(node => node.Span));
        // A fenced block's opening line is separate from its content lines.
        var codeLines = source.Descendants<CodeBlock>()
            .SelectMany(block => block.Lines.Lines.Take(block.Lines.Count)
                .Select(line => line.Line).Prepend(block.Line))
            .ToHashSet();
        var lines = body.Split('\n');
        // MarkdownBody replaces the header with just its line breaks.
        var bodyOffset = content.Length - body.Length;
        var nextLineStart = 0;

        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var lineNumber = i + 1;
            var lineStart = nextLineStart;
            nextLineStart += line.Length + 1;

            // The H1 is the title, where link-shaped text is quoted verbatim.
            if (TitleLineRegex().IsMatch(line)) continue;

            foreach (var link in destinations[i])
                AddMarkdownLink(links, markdown, link, lineNumber);
            if (!codeLines.Contains(i))
                AddWikilinks(links, line, lineNumber, lineStart, bodyOffset, code);
        }

        return links;
    }

    private static void AddMarkdownLink(List<LinkInfo> links, string markdown, LinkInline link, int lineNumber)
    {
        if (string.IsNullOrEmpty(link.Url)) return;
        var raw = markdown[link.Span.Start..(link.Span.End + 1)];
        var labelEnd = raw.IndexOf("](", StringComparison.Ordinal);
        if (labelEnd < 0) return;
        var display = raw[(link.IsImage ? 2 : 1)..labelEnd];
        var target = link.Url;
        var (path, anchor) = SplitAnchor(target);
        var linkType = target.StartsWith("http://") || target.StartsWith("https://")
            ? LinkType.External
            : LinkType.Markdown;
        if (linkType == LinkType.Markdown)
        {
            // Split before unescaping so a literal %23 or %3F stays part of the filename.
            path = Uri.UnescapeDataString(path.Split('?')[0]);
            if (anchor != null) anchor = Uri.UnescapeDataString(anchor);
        }
        links.Add(new LinkInfo(raw, display, path, anchor, linkType, lineNumber));
    }

    private static void AddWikilinks(List<LinkInfo> links, string line, int lineNumber,
        int lineStart, int bodyOffset, Queue<SourceSpan> code)
    {
        foreach (Match match in WikilinkRegex().Matches(line))
        {
            var start = lineStart + match.Index;
            while (code.TryPeek(out var span) && span.End < start)
                code.Dequeue();
            if (code.TryPeek(out var next) && next.Start < start + match.Length)
                continue;

            var path = match.Groups[1].Value;
            var (targetPath, anchor) = SplitAnchor(path);
            var displayText = match.Groups[2].Success ? match.Groups[2].Value : path;
            if (string.IsNullOrWhiteSpace(displayText)) continue;
            links.Add(new LinkInfo(match.Value, displayText, targetPath, anchor,
                LinkType.Wikilink, lineNumber) { WikilinkOffset = bodyOffset + start });
        }
    }

    private static (string path, string? anchor) SplitAnchor(string target)
    {
        var anchorIndex = target.IndexOf('#');
        if (anchorIndex == -1) return (target, null);
        return (target[..anchorIndex], target[(anchorIndex + 1)..]);
    }

    // Neither delimiter can occur inside an alias. Allow a final single ] in labels like [read].
    [GeneratedRegex(@"\[\[([^\[\]|]+)(?:\|((?:(?!\[\[|\]\]).)+\]?))?\]\]")]
    private static partial Regex WikilinkRegex();

    [GeneratedRegex(@"^\s{0,3}#\s")]
    private static partial Regex TitleLineRegex();
}
