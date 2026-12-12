namespace DynaDocs.Rules;

using DynaDocs.Models;
using DynaDocs.Services;

public class UncustomizedDocsRule : RuleBase
{
    private readonly DocumentSpelling _spelling = new();

    public override string Name => "UncustomizedDocs";
    public override string Description => "Foundation docs should be customized";

    public override IEnumerable<Violation> Validate(DocFile doc, List<DocFile> allDocs, string basePath)
    {
        if (Matches(doc.RelativePath, "understand/about.md", basePath))
        {
            if (doc.Content.Contains("[Describe the project in 2-3 sentences]"))
            {
                yield return CreateWarning(doc, "About.md is not customized. Consider updating it.");
            }
        }

        if (Matches(doc.RelativePath, "understand/architecture.md", basePath))
        {
            if (doc.Content.Contains("**Fill this in.**"))
            {
                yield return CreateWarning(doc, "Architecture.md is not customized. Consider updating it.");
            }
        }
    }

    private bool Matches(string path, string suffix, string basePath)
    {
        if (!path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)) return false;
        var prefix = path[..^suffix.Length];
        return (prefix.Length == 0 || prefix.EndsWith('/'))
            && _spelling.MatchesFile(basePath, prefix + suffix, path);
    }
}
