namespace DynaDocs.Rules;

using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Utils;

public class BrokenLinksRule : RuleBase
{
    private readonly ILinkResolver _linkResolver;
    private readonly string? _projectRoot;

    public override string Name => "BrokenLinks";
    public override string Description => "All internal links must point to existing files and anchors";

    public BrokenLinksRule(ILinkResolver linkResolver)
    {
        _linkResolver = linkResolver;
    }

    internal BrokenLinksRule(ILinkResolver linkResolver, string projectRoot) : this(linkResolver) =>
        _projectRoot = projectRoot;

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
            if (isAsset)
                return File.Exists(PathUtils.ResolvePath(Path.Combine(basePath, doc.RelativePath), link.Target));
            if (_linkResolver.ResolveLink(doc, link, allDocs, basePath)) return true;
            if (_projectRoot == null || link.Target.Length == 0 || Path.IsPathRooted(link.Target)) return false;

            // A package README belongs to the project, but isn't part of the docs scan.
            var file = PathUtils.ResolvePath(doc.FilePath, link.Target);
            if (PathContainment.ScopeWithin(file, basePath) || !PathContainment.Within(file, _projectRoot)
                || !File.Exists(file)) return false;
            var expected = Path.Combine(PathContainment.Real(_projectRoot), Path.GetRelativePath(_projectRoot, file));
            if (!PathContainment.Same(PathContainment.Real(file), expected)) return false;
            return link.Anchor == null || new MarkdownParser().ExtractAnchors(File.ReadAllText(file))
                .Contains(link.Anchor, StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }
}
