namespace DynaDocs.Rules;

using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Utils;

public class BrokenLinksRule : RuleBase
{
    private readonly ILinkResolver _linkResolver;

    public override string Name => "BrokenLinks";
    public override string Description => "All internal links must point to existing files and anchors";

    public BrokenLinksRule(ILinkResolver linkResolver)
    {
        _linkResolver = linkResolver;
    }

    public override IEnumerable<Violation> Validate(DocFile doc, List<DocFile> allDocs, string basePath)
    {
        if (doc.ParseError != null)
            yield return CreateError(doc, doc.ParseError);

        foreach (var link in doc.Links.Where(l => l.Type != LinkType.External))
        {
            if (link.Type == LinkType.Wikilink)
            {
                continue;
            }

            // For non-markdown links (images, etc.), check if file exists on disk.
            // Empty target ([label](#anchor)) flows to the resolver branch.
            var isAsset = link.Target.Length > 0 && !link.Target.EndsWith(".md", StringComparison.OrdinalIgnoreCase);

            if (!Resolves(doc, link, isAsset, allDocs, basePath))
            {
                var anchorInfo = !isAsset && link.Anchor != null ? $"#{link.Anchor}" : "";
                yield return CreateError(doc, $"Broken link: {link.Target}{anchorInfo}", link.LineNumber);
            }
        }
    }

    private bool Resolves(DocFile doc, LinkInfo link, bool isAsset, List<DocFile> allDocs, string basePath)
    {
        try
        {
            return isAsset
                ? File.Exists(PathUtils.ResolvePath(Path.Combine(basePath, doc.RelativePath), link.Target))
                : _linkResolver.ResolveLink(doc, link, allDocs, basePath);
        }
        // A target the path APIs reject as malformed (a NUL, or past Windows' length limit) points nowhere.
        catch (Exception ex) when (ex is ArgumentException or PathTooLongException or NotSupportedException)
        {
            return false;
        }
    }
}
