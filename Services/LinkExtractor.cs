namespace DynaDocs.Services;

using System.Text.RegularExpressions;
using DynaDocs.Models;
using Markdig;
using Markdig.Helpers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

internal static partial class LinkExtractor
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UsePreciseSourceLocation().Build();

    public static List<LinkInfo> Extract(string content, bool includeReferences = false)
    {
        var links = new List<LinkInfo>();
        var body = FrontmatterExtractor.MarkdownBody(content);
        // Markdig replaces NUL. Keep the invalid path for the broken-link diagnostic.
        var markdown = body.Replace("\0", "%00", StringComparison.Ordinal);
        var document = Markdown.Parse(markdown, Pipeline);
        var destinations = document.Descendants<LinkInline>().ToLookup(link => link.Line);
        var syntax = WikilinkSyntax(body, markdown == body ? document : Markdown.Parse(body, Pipeline));
        // A fenced block's opening line is separate from its content lines.
        var codeLines = document.Descendants<CodeBlock>()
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
            if (!includeReferences && TitleLineRegex().IsMatch(line)) continue;

            foreach (var link in destinations[i])
                AddMarkdownLink(links, markdown, link, lineNumber, includeReferences);
            if (syntax != null && !codeLines.Contains(i))
                AddWikilinks(links, line, lineNumber, bodyOffset + lineStart, syntax.AsSpan(lineStart, line.Length));
        }

        return links;
    }

    internal static void EscapeImagePrefix(System.Text.StringBuilder rewritten, string source, int start)
    {
        if (start > 0 && source[start - 1] == '!' && !IsEscaped(source, start - 1))
            rewritten.Insert(rewritten.Length - 1, '\\');
    }

    // QUIRK(CommonMark): a definition can turn [text][label](path) into a reference ending at [label].
    internal static void EscapeReferenceCollisions(System.Text.StringBuilder rewritten,
        List<(int Start, int End, bool AfterUnresolved)> labels)
    {
        var adjacentLabels = labels
            .Where(label => label.Start > 0 && rewritten[label.Start - 1] == ']')
            .ToDictionary(label => label.End);
        if (adjacentLabels.Count == 0) return;
        var body = FrontmatterExtractor.MarkdownBody(rewritten.ToString());
        var offset = rewritten.Length - body.Length;
        var document = Markdown.Parse(body, Pipeline);
        // Work backwards so each insertion preserves the remaining source offsets.
        foreach (var link in document.Descendants<LinkInline>().Reverse())
        {
            if (!adjacentLabels.TryGetValue(offset + link.Span.End, out var label)
                || offset + link.Span.Start >= label.Start - 1) continue;

            const string invisibleSeparator = "<!-- -->";
            if (label.AfterUnresolved)
                rewritten.Insert(label.Start, invisibleSeparator);
            else
                rewritten.Insert(label.Start - 1, '\\');
        }
    }

    private static void AddMarkdownLink(List<LinkInfo> links, string markdown, LinkInline link, int lineNumber, bool includeReferences)
    {
        if (string.IsNullOrEmpty(link.Url)) return;
        var raw = markdown[link.Span.Start..(link.Span.End + 1)];
        var labelEnd = raw.IndexOf("](", StringComparison.Ordinal);
        if (labelEnd < 0 && !includeReferences) return;
        var start = link.IsImage ? 2 : 1;
        var display = labelEnd < 0 ? raw : raw[start..labelEnd];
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

    // Code can be literal alias text. A Markdown link, including its title, is
    // a separate token. Mark it as a line break that no wikilink can cross.
    private static char[]? WikilinkSyntax(string body, MarkdownDocument source)
    {
        if (!body.Contains("[[", StringComparison.Ordinal)) return null;
        var syntax = body.ToCharArray();
        var html = new HtmlMask(body, syntax);
        foreach (var node in source.Descendants())
        {
            if (node is CodeInline)
                syntax.AsSpan(node.Span.Start, node.Span.Length).Fill(' ');
            else if (node is LinkInline or AutolinkInline or LinkReferenceDefinition)
                syntax.AsSpan(node.Span.Start, node.Span.Length).Fill('\n');
            else if (node is HtmlInline or HtmlBlock)
                html.Apply(node);
        }
        return syntax;
    }

    private sealed class HtmlMask(string body, char[] syntax)
    {
        private int? _anchorStart;
        private (int Start, string End)? _literal;

        public void Apply(MarkdownObject node)
        {
            if (node is HtmlBlock ||
                node is HtmlInline inline && inline.Tag.StartsWith("<!--", StringComparison.Ordinal))
                syntax.AsSpan(node.Span.Start, node.Span.Length).Fill('\n');

            if (node is HtmlInline tag && _literal == null)
            {
                MaskAnchor(node, tag.Tag);
                return;
            }

            if (_literal == null && node is not HtmlBlock
                { Type: HtmlBlockType.InterruptingBlock or HtmlBlockType.NonInterruptingBlock or HtmlBlockType.Comment })
                return;

            var slice = new StringSlice(body, node.Span.Start, node.Span.End);
            while (!slice.IsEmpty)
            {
                if (_literal is { } literal)
                {
                    if (!FinishLiteral(ref slice, literal.Start, literal.End)) return;
                }
                else if (body.AsSpan(slice.Start, slice.Length).StartsWith("<!--"))
                {
                    _literal = (slice.Start, "-->");
                    slice.Start += 4;
                }
                else if (slice.CurrentChar == '<' && HtmlHelper.TryParseHtmlTag(ref slice, out var raw))
                    MaskBlockTag(node, raw, slice.Start);
                else
                    slice.NextChar();
            }
        }

        private void MaskBlockTag(MarkdownObject node, string tag, int contentStart)
        {
            var text = RawTextTagRegex().Match(tag);
            if (text.Success)
                _literal = (contentStart, "</" + text.Groups[1].Value);
            else
                MaskAnchor(node, tag);
        }

        // QUIRK(CommonMark): A blank line can split an HTML comment across blocks of different types.
        private bool FinishLiteral(ref StringSlice slice, int start, string terminator)
        {
            while (!slice.IsEmpty)
            {
                var end = body.IndexOf(terminator, slice.Start, slice.Length, StringComparison.OrdinalIgnoreCase);
                if (end < 0) return false;
                slice.Start = end + terminator.Length;
                if (terminator != "-->")
                {
                    const string htmlWhitespace = " \t\n\f\r";
                    while (!slice.IsEmpty && htmlWhitespace.Contains(slice.CurrentChar)) slice.NextChar();
                    if (slice.IsEmpty || slice.CurrentChar != '>') continue;
                    slice.NextChar();
                }
                syntax.AsSpan(start, slice.Start - start).Fill('\n');
                _literal = null;
                return true;
            }
            return false;
        }

        private void MaskAnchor(MarkdownObject node, string tag)
        {
            if (!AnchorTagRegex().IsMatch(tag)) return;
            if (node is HtmlInline)
                syntax.AsSpan(node.Span.Start, node.Span.Length).Fill('\n');
            var closing = tag[1] == '/';
            if (closing && _anchorStart is { } start && start < node.Span.Start)
                syntax.AsSpan(start, node.Span.Start - start).Fill('\n');
            _anchorStart = closing ? null : node.Span.End + 1;
        }
    }

    private static void AddWikilinks(List<LinkInfo> links, string line, int lineNumber,
        int lineOffset, ReadOnlySpan<char> syntax)
    {
        foreach (var match in WikilinkStartRegex().EnumerateMatches(syntax))
        {
            var start = match.Index;
            if (IsEscaped(line, start)) continue;

            var separator = start + match.Length;
            var alias = syntax[separator] == '|';
            var end = alias ? AliasEnd(syntax, separator + 1) : separator;
            if (end < 0) continue;

            var path = line[(start + 2)..separator];
            var (targetPath, anchor) = SplitAnchor(path);
            var displayText = alias ? line[(separator + 1)..end] : path;
            if (string.IsNullOrWhiteSpace(displayText)) continue;
            links.Add(new LinkInfo(line[start..(end + 2)], displayText, targetPath, anchor,
                LinkType.Wikilink, lineNumber) { WikilinkOffset = lineOffset + start });
        }
    }

    private static bool IsEscaped(string line, int start)
    {
        int i = start;
        while (i > 0 && line[i - 1] == '\\') i--;
        return (start - i) % 2 != 0;
    }

    private static int AliasEnd(ReadOnlySpan<char> syntax, int start)
    {
        int depth = 0;
        int fallback = -1;
        for (int i = start; i < syntax.Length; i++)
        {
            if (syntax[i] == '\n' || syntax[i..].StartsWith("[[")) break;
            if (syntax[i] == '[') depth++;
            if (syntax[i] != ']') continue;

            var run = syntax[i..].Length - syntax[i..].TrimStart(']').Length;
            // If the groups cannot consume the whole run, reserve the delimiter.
            // A nonempty label may also include one literal trailing bracket.
            if (run >= 2 && run > depth)
                return i + Math.Min(run - 2, depth + (i > start ? 1 : 0));

            // A balanced group like list[i[j]] can continue. Keep the first
            // possible end if there is no separate delimiter before the next link.
            if (run >= 2 && fallback < 0) fallback = i + run - 2;
            depth = Math.Max(0, depth - run);
            i += run - 1;
        }
        return fallback;
    }

    private static (string path, string? anchor) SplitAnchor(string target)
    {
        var anchorIndex = target.IndexOf('#');
        if (anchorIndex == -1) return (target, null);
        return (target[..anchorIndex], target[(anchorIndex + 1)..]);
    }

    [GeneratedRegex(@"^<(script|style|textarea|title)(?=[\s/>])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RawTextTagRegex();

    [GeneratedRegex(@"^</?[aA](?=[\s/>])")]
    private static partial Regex AnchorTagRegex();

    [GeneratedRegex(@"\[\[[^\[\]|\n]+(?=\||\]\])")]
    private static partial Regex WikilinkStartRegex();

    [GeneratedRegex(@"^\s{0,3}#\s")]
    private static partial Regex TitleLineRegex();
}
