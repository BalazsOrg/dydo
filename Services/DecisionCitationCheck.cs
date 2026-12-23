namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

internal sealed class DecisionCitationCheck(string projectRoot, ILookup<string, DocFile> allDocs)
{
    private readonly Dictionary<string, PrincipleList> _lists = new(StringComparer.Ordinal);

    public static List<Violation> Validate(List<DocFile> selected, List<DocFile> allDocs, string docsRoot)
    {
        var check = new DecisionCitationCheck(PathUtils.FindProjectRoot(docsRoot) ?? docsRoot, PrincipleList.ByTitle(allDocs));
        return selected.Where(doc => doc.Frontmatter?.Type == "decision")
            .SelectMany(doc => DecisionCitation.Read(doc.Content).Select(citation => check.Finding(doc.RelativePath, citation)))
            .OfType<Violation>().ToList();
    }

    private Violation? Finding(string file, DecisionCitation citation)
    {
        Violation Found(ViolationSeverity severity, string problem) => new(file, "DecisionCitation", problem, severity, citation.Line);

        if (citation.TimedOut)
            return Found(ViolationSeverity.Warning, $"{citation.Field} takes too long to read; write it as a plain list");
        if (citation.Slug is not { } slug)
            return Found(ViolationSeverity.Warning, citation.Field == "applies"
                ? "applies has an entry dydo cannot read; write each one as a slug"
                : "weighed has an entry dydo cannot read; write '<slug> over <slug>, because <reason>', in quotes inside [ ]");

        var lists = Candidates(slug).Where(list => list.Exists).ToList();
        if (lists.Any(list => list.Declares(slug))) return null;
        var cites = $"{citation.Field} cites '{slug}'";
        if (lists.Any(list => list.Retired(slug)))
            return citation.Field == "applies" ? null : Found(ViolationSeverity.Warning, $"{cites}, which is retired");
        if (lists.Count == 0)
            return Found(ViolationSeverity.Warning, $"{cites}, but this project has no list of principles for that prefix");
        var doubts = lists.SelectMany(list => list.Doubts(slug)).ToList();
        return doubts.Count > 0
            ? Found(ViolationSeverity.Warning, $"{cites}, which dydo cannot confirm: {string.Join("; ", doubts)}")
            : Found(ViolationSeverity.Error, $"{cites}, which is no principle or axiom of this project");
    }

    private IEnumerable<PrincipleList> Candidates(string slug)
    {
        for (var end = slug.IndexOf('-'); end > 0; end = slug.IndexOf('-', end + 1))
        {
            var name = slug[..end];
            if (!_lists.TryGetValue(name, out var list))
                _lists[name] = list = PrincipleList.Read(name, projectRoot, allDocs);
            yield return list;
        }
    }
}
