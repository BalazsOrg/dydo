namespace DynaDocs.Services;

using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

internal static partial class AnchorExtractor
{
    public static (string? Title, List<string> Anchors) Extract(string content, MarkdownPipeline pipeline)
    {
        string? title = null;
        var anchors = new List<string>();
        var document = Markdown.Parse(content, pipeline);

        foreach (var heading in document.Descendants<HeadingBlock>())
        {
            if (heading.Inline == null) continue;
            var text = GetHeadingText(heading.Inline);
            if (title == null && heading is { Level: 1, IsSetext: false, Parent: MarkdownDocument }
                && !string.IsNullOrWhiteSpace(text))
                title = text.Trim();
            var anchor = GenerateAnchor(text);
            if (!string.IsNullOrEmpty(anchor))
            {
                anchors.Add(anchor);
            }
        }

        return (title, anchors);
    }

    private static string GetHeadingText(ContainerInline heading) =>
        string.Concat(heading.Descendants<LeafInline>().Select(inline => inline switch
        {
            LiteralInline literal => literal.Content.ToString(),
            CodeInline code => code.Content,
            _ => ""
        }));

    internal static string GenerateAnchor(string text)
    {
        return AnchorCleanupRegex()
            .Replace(text.ToLowerInvariant().Replace(' ', '-'), "");
    }

    [GeneratedRegex(@"[^\w\-]")]
    private static partial Regex AnchorCleanupRegex();
}
