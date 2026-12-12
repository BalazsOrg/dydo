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
        // Markdig replaces NUL. Keep the invalid path for the broken-link diagnostic.
        var markdown = content.Replace("\0", "%00", StringComparison.Ordinal);
        var destinations = Markdown.Parse(markdown, Pipeline).Descendants<LinkInline>().ToLookup(link => link.Line);
        var lines = content.Split('\n');
        var inCodeBlock = false;
        var inFrontmatter = false;

        for (int i = 0; i < lines.Length; i++)
        {
            var line = lines[i];
            var lineNumber = i + 1;

            if (ShouldSkipLine(line, i, ref inFrontmatter, ref inCodeBlock))
                continue;

            foreach (var link in destinations[i])
                AddMarkdownLink(links, markdown, link, lineNumber);
            AddWikilinks(links, line, lineNumber);
        }

        return links;
    }

    private static bool ShouldSkipLine(string line, int index,
        ref bool inFrontmatter, ref bool inCodeBlock)
    {
        // Frontmatter is YAML metadata, not markdown; a link-shaped title: value is not a link
        if (line.TrimEnd('\r') == "---" && (index == 0 || inFrontmatter))
        {
            inFrontmatter = index == 0;
            return true;
        }

        if (inFrontmatter)
            return true;

        if (line.TrimStart().StartsWith("```"))
        {
            inCodeBlock = !inCodeBlock;
            return true;
        }

        // The H1 IS the doc title; link-shaped text in it is quoted verbatim, not navigable
        return inCodeBlock || TitleLineRegex().IsMatch(line);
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

    private static void AddWikilinks(List<LinkInfo> links, string line, int lineNumber)
    {
        foreach (Match match in WikilinkRegex().Matches(line))
        {
            if (IsInsideInlineCode(line, match.Index))
                continue;

            var path = match.Groups[1].Value;
            var (targetPath, anchor) = SplitAnchor(path);
            var displayText = match.Groups[2].Success ? match.Groups[2].Value : path;
            links.Add(new LinkInfo(match.Value, displayText, targetPath, anchor,
                LinkType.Wikilink, lineNumber));
        }
    }

    private static (string path, string? anchor) SplitAnchor(string target)
    {
        var anchorIndex = target.IndexOf('#');
        if (anchorIndex == -1) return (target, null);
        return (target[..anchorIndex], target[(anchorIndex + 1)..]);
    }

    private static bool IsInsideInlineCode(string line, int position)
    {
        var backtickCount = 0;
        for (int i = 0; i < position && i < line.Length; i++)
        {
            if (line[i] == '`')
                backtickCount++;
        }
        return backtickCount % 2 == 1;
    }

    [GeneratedRegex(@"\[\[([^\]|]+)(?:\|([^\]]+))?\]\]")]
    private static partial Regex WikilinkRegex();

    [GeneratedRegex(@"^\s{0,3}#\s")]
    private static partial Regex TitleLineRegex();
}
