namespace DynaDocs.Services;

using DynaDocs.Models;

internal sealed class DecisionCitationCheck(string projectRoot, ILookup<string, DocFile> allDocs)
{
    private enum Standing { Declared, Retired, NoList, Doubtful, Refuted }

    private readonly HashSet<string> _names = PrincipleList.Names(projectRoot, allDocs);
    private readonly Dictionary<string, PrincipleList> _lists = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (Standing Standing, string Doubts)> _judged = new(StringComparer.Ordinal);

    public static List<Violation> Validate(List<DocFile> selected, List<DocFile> allDocs, string docsRoot, IConfigService config)
    {
        var check = new DecisionCitationCheck(config.GetProjectRoot(docsRoot) ?? docsRoot, PrincipleList.ByTitle(allDocs));
        return selected.Where(doc => doc.Frontmatter?.Type == "decision")
            .SelectMany(doc => DecisionCitation.Read(doc.Content).Select(citation => check.Finding(doc.RelativePath, citation)))
            .OfType<Violation>().ToList();
    }

    private Violation? Finding(string file, DecisionCitation citation)
    {
        Violation Found(ViolationSeverity severity, string problem) => new(file, "DecisionCitation", problem, severity, citation.Line);

        if (citation.Duplicate)
            return Found(ViolationSeverity.Warning, $"duplicate {citation.Field} key. Combine the entries in one list so dydo can check them all.");
        if (citation.TimedOut)
            return Found(ViolationSeverity.Warning, $"{citation.Field} takes too long to read; write it as a plain list");
        if (citation.Slug is not { } slug)
            return Found(ViolationSeverity.Warning, citation.Field == "applies"
                ? "applies has an entry dydo cannot read; write each one as a slug"
                : "weighed has an entry dydo cannot read; write '<slug> over <slug>, because <reason>', in quotes inside [ ]");

        if (!_judged.TryGetValue(slug, out var judged))
            _judged[slug] = judged = Judge(slug);
        var cites = $"{citation.Field} cites '{slug}'";
        return judged.Standing switch
        {
            Standing.Declared => null,
            Standing.Retired => citation.Field == "applies" ? null : Found(ViolationSeverity.Warning, $"{cites}, which is retired"),
            Standing.NoList => Found(ViolationSeverity.Warning, $"{cites}, but this project has no list of principles for that prefix"),
            Standing.Doubtful => Found(ViolationSeverity.Warning, $"{cites}, which dydo cannot confirm: {judged.Doubts}"),
            _ => Found(ViolationSeverity.Error, $"{cites}, which is no principle or axiom of this project"),
        };
    }

    private (Standing Standing, string Doubts) Judge(string slug)
    {
        var lists = Candidates(slug).Where(list => list.Exists).ToList();
        if (lists.Any(list => list.Declares(slug))) return (Standing.Declared, "");
        if (lists.Any(list => list.Retired(slug))) return (Standing.Retired, "");
        if (lists.Count == 0) return (Standing.NoList, "");
        var doubts = string.Join("; ", lists.SelectMany(list => list.Doubts(slug)));
        return (doubts.Length > 0 ? Standing.Doubtful : Standing.Refuted, doubts);
    }

    private IEnumerable<PrincipleList> Candidates(string slug)
    {
        for (var end = slug.IndexOf('-'); end > 0; end = slug.IndexOf('-', end + 1))
        {
            if (!_names.GetAlternateLookup<ReadOnlySpan<char>>().Contains(slug.AsSpan(0, end))) continue;
            var name = slug[..end];
            if (!_lists.TryGetValue(name, out var list))
                _lists[name] = list = PrincipleList.Read(name, projectRoot, allDocs);
            yield return list;
        }
    }
}
