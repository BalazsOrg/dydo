namespace DynaDocs.Services;

using System.Text.RegularExpressions;
using Markdig;
using DynaDocs.Models;

public partial class MarkdownParser : IMarkdownParser
{
    private readonly MarkdownPipeline _pipeline;

    public MarkdownParser()
    {
        _pipeline = new MarkdownPipelineBuilder()
            .UseAutoIdentifiers()
            .Build();
    }

    public DocFile Parse(string filePath, string basePath)
    {
        var content = File.ReadAllText(filePath);
        var relativePath = Path.GetRelativePath(basePath, filePath);

        var docFile = new DocFile
        {
            // Only Windows uses '\' as a separator; elsewhere it is a name character, and this
            // path is the one fix writes through.
            FilePath = Utils.PathUtils.DocumentPath(filePath),
            RelativePath = Utils.PathUtils.DocumentPath(relativePath),
            FileName = Path.GetFileName(filePath),
            Content = content
        };

        docFile.Frontmatter = ExtractFrontmatter(content);
        docFile.HasFrontmatter = docFile.Frontmatter != null;
        docFile.Title = ExtractTitle(content);
        docFile.SummaryParagraph = ExtractSummaryParagraph(content);
        try
        {
            (docFile.Links, docFile.Anchors) = (ExtractLinks(content), ExtractAnchors(content));
        }
        catch (ArgumentException error)
        {
            docFile.ParseError = $"dydo cannot parse this file, so it does not know its links: {error.Message}";
        }

        return docFile;
    }

    public List<LinkInfo> ExtractLinks(string content) => LinkExtractor.Extract(content);

    public Frontmatter? ExtractFrontmatter(string content) => FrontmatterExtractor.Extract(content);

    public string? ExtractTitle(string content)
    {
        var contentAfterFrontmatter = FrontmatterExtractor.RemoveFrontmatter(content);
        var match = TitleRegex().Match(contentAfterFrontmatter);
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }

    public string? ExtractSummaryParagraph(string content)
    {
        var contentAfterFrontmatter = FrontmatterExtractor.RemoveFrontmatter(content);
        var lines = contentAfterFrontmatter.Split('\n');

        int i = 0;
        for (; i < lines.Length; i++)
        {
            if (lines[i].Trim().StartsWith("# ")) { i++; break; }
        }
        if (i >= lines.Length) return null;

        for (; i < lines.Length; i++)
        {
            if (!string.IsNullOrWhiteSpace(lines[i])) break;
        }
        if (i >= lines.Length) return null;

        var summaryLines = new List<string>();
        for (; i < lines.Length; i++)
        {
            var trimmed = lines[i].Trim();
            if (string.IsNullOrWhiteSpace(trimmed) || trimmed.StartsWith('#') || trimmed.StartsWith("---"))
                break;
            summaryLines.Add(trimmed);
        }

        return summaryLines.Count > 0 ? string.Join(" ", summaryLines) : null;
    }

    public List<string> ExtractAnchors(string content) =>
        AnchorExtractor.Extract(FrontmatterExtractor.MarkdownBody(content), _pipeline);

    [GeneratedRegex(@"^#\s+(.+)$", RegexOptions.Multiline)]
    private static partial Regex TitleRegex();
}
