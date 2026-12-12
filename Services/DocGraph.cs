namespace DynaDocs.Services;

using DynaDocs.Models;

public class DocGraph : IDocGraph
{
    private readonly ILinkResolver _linkResolver;
    private readonly Dictionary<string, List<(string Target, int LineNumber)>> _outgoing = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<(string Source, int LineNumber)>> _incoming = new(StringComparer.Ordinal);
    internal DocumentLookup Documents { get; private set; } = new([], "");

    public DocGraph(ILinkResolver linkResolver)
    {
        _linkResolver = linkResolver;
    }

    public void Build(List<DocFile> docs, string basePath)
    {
        _outgoing.Clear();
        _incoming.Clear();
        Documents = new DocumentLookup(docs, basePath);

        foreach (var doc in docs)
        {
            var sourcePath = doc.RelativePath;
            _outgoing[sourcePath] = [];

            foreach (var link in doc.Links)
            {
                var target = _linkResolver.ResolveToRelativeKey(doc, link, basePath);
                if (target == null || Documents.Find(target) is not { } targetDoc) continue;
                var targetPath = targetDoc.RelativePath;

                _outgoing[sourcePath].Add((targetPath, link.LineNumber));

                _incoming.TryAdd(targetPath, []);
                _incoming[targetPath].Add((sourcePath, link.LineNumber));
            }
        }
    }

    public List<(string Doc, int LineNumber)> GetIncoming(string docPath)
    {
        return _incoming.GetValueOrDefault(docPath, []);
    }

    public List<(string Doc, int Degree)> GetWithinDegree(string docPath, int maxDegree)
    {
        if (!HasDoc(docPath))
            return [];

        var result = new List<(string, int)>();
        var visited = new HashSet<string>(StringComparer.Ordinal) { docPath };
        var queue = new Queue<(string Doc, int Degree)>();

        queue.Enqueue((docPath, 0));

        while (queue.Count > 0)
        {
            var (doc, degree) = queue.Dequeue();

            if (degree > 0)
                result.Add((doc, degree));

            if (degree >= maxDegree)
                continue;

            var outgoing = _outgoing.GetValueOrDefault(doc, []);
            foreach (var (target, _) in outgoing)
            {
                if (visited.Add(target))
                    queue.Enqueue((target, degree + 1));
            }
        }

        return result;
    }

    public bool HasDoc(string docPath)
    {
        return _outgoing.ContainsKey(docPath);
    }

    public List<(string Doc, int IncomingCount)> GetStats()
    {
        return _outgoing.Keys
            .Select(doc => (doc, _incoming.GetValueOrDefault(doc, []).Count))
            .OrderByDescending(x => x.Item2)
            .ThenBy(x => x.Item1)
            .ToList();
    }
}
