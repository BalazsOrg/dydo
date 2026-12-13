namespace DynaDocs.Commands;

using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Utils;

internal static class FixFileHandler
{
    public static (int renamed, List<string> conflicts) FixNaming(List<DocFile> docs)
    {
        var renamed = 0;
        var conflicts = new List<string>();

        foreach (var doc in docs.ToList())
        {
            if (IsExcludedPath(doc.RelativePath))
                continue;

            if (PathUtils.IsKebabCase(doc.FileName))
                continue;

            var newName = PathUtils.ToKebabCase(Path.GetFileNameWithoutExtension(doc.FileName)) + ".md";
            var newPath = Path.Combine(Path.GetDirectoryName(doc.FilePath)!, newName);

            if (File.Exists(newPath))
            {
                conflicts.Add($"{doc.RelativePath} - Rename conflict: {newName} already exists");
                continue;
            }

            try
            {
                File.Move(doc.FilePath, newPath);
                ConsoleOutput.WriteSuccess($"  ✓ Renamed {doc.FileName} -> {newName}");
                renamed++;
            }
            catch (IOException ex)
            {
                conflicts.Add($"{doc.RelativePath} - Rename failed: {ex.Message}");
            }
        }

        return (renamed, conflicts);
    }

    public static (int converted, List<string> manualFixes) FixWikilinks(List<DocFile> docsToFix, List<DocFile> resolutionCorpus)
    {
        var linkResolver = new LinkResolver();
        var linksConverted = 0;
        var manualFixes = new List<string>();

        foreach (var doc in docsToFix)
        {
            var wikilinks = doc.Links.Where(l => l.Type == LinkType.Wikilink).ToList();
            if (wikilinks.Count == 0) continue;

            var rewritten = new System.Text.StringBuilder(doc.Content.Length);
            var labels = new List<(int Start, int End, bool AfterUnresolved)>();
            var unresolvedEnd = -1;
            var unchangedStart = 0;

            foreach (var link in wikilinks)
            {
                var resolvedPath = linkResolver.FindFileByName(link.Target + ".md", resolutionCorpus);
                if (resolvedPath != null)
                {
                    var relativePath = PathUtils.GetRelativePath(doc.RelativePath, resolvedPath);
                    var destination = string.Join('/', relativePath.Split('/').Select(Uri.EscapeDataString));
                    if (link.Anchor != null)
                        destination += "#" + Uri.EscapeDataString(link.Anchor);
                    var label = string.Concat(link.DisplayText.Select(c =>
                        @"\[]*_`<&".Contains(c) ? "\\" + c : c.ToString()));
                    rewritten.Append(doc.Content, unchangedStart, link.WikilinkOffset - unchangedStart);
                    LinkExtractor.EscapeImagePrefix(rewritten, doc.Content, link.WikilinkOffset);
                    labels.Add((rewritten.Length, rewritten.Length + label.Length + 1,
                        link.WikilinkOffset == unresolvedEnd));
                    rewritten.Append($"[{label}]({destination})");
                    unchangedStart = link.WikilinkOffset + link.RawText.Length;
                    linksConverted++;
                }
                else
                {
                    unresolvedEnd = link.WikilinkOffset + link.RawText.Length;
                    manualFixes.Add($"{doc.RelativePath} - Ambiguous wikilink: {link.RawText}");
                }
            }

            if (unchangedStart > 0)
            {
                rewritten.Append(doc.Content.AsSpan(unchangedStart));
                LinkExtractor.EscapeReferenceCollisions(rewritten, labels);
                File.WriteAllText(doc.FilePath, rewritten.ToString());
            }
        }

        return (linksConverted, manualFixes);
    }

    public static List<string> FindManualFixes(List<DocFile> docs)
    {
        var manualFixNeeded = new List<string>();

        foreach (var doc in docs)
        {
            if (IsExcludedPath(doc.RelativePath))
                continue;

            if (!doc.HasFrontmatter)
                manualFixNeeded.Add($"{doc.RelativePath} - Add frontmatter");
        }

        return manualFixNeeded;
    }

    private static bool IsExcludedPath(string relativePath)
    {
        var normalized = PathUtils.NormalizePath(relativePath);

        if (normalized.StartsWith("agents/", StringComparison.OrdinalIgnoreCase))
            return true;

        return false;
    }
}
