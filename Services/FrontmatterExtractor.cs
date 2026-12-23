namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

internal static class FrontmatterExtractor
{
    public static Frontmatter? Extract(string content)
    {
        var fields = FrontmatterParser.ParseFields(content);
        if (fields == null) return null;

        var frontmatter = new Frontmatter();

        foreach (var (key, value) in fields)
        {
            switch (key.ToLowerInvariant())
            {
                case "area": frontmatter.Area = value; break;
                case "type": frontmatter.Type = value; break;
                case "status": frontmatter.Status = value; break;
                case "date": frontmatter.Date = value; break;
            }
        }

        return frontmatter;
    }

    public static string RemoveFrontmatter(string content) =>
        FrontmatterParser.StripFrontmatter(content);

    // Keep source line numbers and body indentation, without letting YAML start a Markdown block.
    public static string MarkdownBody(string content)
    {
        if (FrontmatterParser.Bounds(content) is not { } bounds) return content;
        var skippedLines = content.AsSpan(0, bounds.BodyStart).Count('\n');
        return new string('\n', skippedLines) + content[bounds.BodyStart..];
    }
}
