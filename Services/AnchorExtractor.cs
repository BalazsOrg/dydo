namespace DynaDocs.Services;

using System.Text.RegularExpressions;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

internal static partial class AnchorExtractor
{
    public static List<string> Extract(string content, MarkdownPipeline pipeline)
    {
        var anchors = new List<string>();
        var document = Markdown.Parse(content, pipeline);

        foreach (var heading in document.Descendants<HeadingBlock>())
        {
            if (heading.Inline == null) continue;
            var text = GetHeadingText(heading.Inline);
            var anchor = GenerateAnchor(text);
            if (!string.IsNullOrEmpty(anchor))
            {
                anchors.Add(anchor);
            }
        }

        return anchors;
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
