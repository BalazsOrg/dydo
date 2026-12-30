namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

public class LinkResolver : ILinkResolver
{
    private DocumentLookup? _documents;

    public bool ResolveLink(DocFile sourceDoc, LinkInfo link, List<DocFile> allDocs, string basePath)
    {
        if (link.Type == LinkType.External) return true;

        if (link.Target.Length == 0)
            return ValidateAnchor(link.Anchor, sourceDoc);

        return ResolveDocument(sourceDoc, link, allDocs, basePath) != null;
    }

    internal DocFile? ResolveDocument(DocFile sourceDoc, LinkInfo link, List<DocFile> allDocs, string basePath)
    {
        var target = ResolveToRelativeKey(sourceDoc, link, basePath);
        if (target == null) return null;
        if (_documents?.Docs != allDocs || _documents.BasePath != basePath)
            _documents = new DocumentLookup(allDocs, basePath);
        var targetDoc = _documents.Find(target);
        return targetDoc != null && ValidateAnchor(link.Anchor, targetDoc) ? targetDoc : null;
    }

    public string? ResolveToRelativeKey(DocFile sourceDoc, LinkInfo link, string basePath)
    {
        if (link.Type == LinkType.External) return null;
        if (link.Target.Length == 0) return null;

        try
        {
            var resolvedPath = PathUtils.ResolvePath(
                Path.Combine(basePath, sourceDoc.RelativePath),
                link.Target
            );
            var relative = Path.GetRelativePath(basePath, resolvedPath);
            return PathUtils.DocumentPath(relative);
        }
        // A target the path APIs reject as malformed (a NUL, or past Windows' length limit) points nowhere.
        catch (Exception ex) when (ex is ArgumentException or PathTooLongException or NotSupportedException)
        {
            return null;
        }
    }

    public string? FindFileByName(string fileName, List<DocFile> allDocs)
    {
        var withExtension = fileName + ".md";
        var matches = allDocs.Where(d =>
            d.FileName.Equals(fileName, StringComparison.OrdinalIgnoreCase) ||
            d.FileName.Equals(withExtension, StringComparison.OrdinalIgnoreCase)
        ).ToList();
        if (matches.Count > 1)
            matches = matches.Where(d => d.FileName.Equals(fileName, PathContainment.Comparison) ||
                d.FileName.Equals(withExtension, PathContainment.Comparison)).ToList();

        return matches.Count == 1 ? matches[0].RelativePath : null;
    }

    public bool ValidateAnchor(string? anchor, DocFile targetDoc)
    {
        if (anchor == null || targetDoc.ParseError != null) return true;
        return targetDoc.Anchors.Contains(anchor, StringComparer.OrdinalIgnoreCase);
    }
}
