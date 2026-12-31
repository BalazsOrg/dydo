namespace DynaDocs.Services;

using DynaDocs.Models;

internal sealed class DocumentLookup(List<DocFile> docs, string basePath)
{
    private readonly ILookup<string, DocFile> _byPath = IndexByPath(docs);
    private readonly DocumentSpelling _spelling = new();

    public List<DocFile> Docs => docs;
    public string BasePath => basePath;

    public DocFile? FindByName(string name)
    {
        var matches = docs.Where(d => d.FileName.Equals(name, StringComparison.OrdinalIgnoreCase))
            .Where(d => Find(d.RelativePath[..^d.FileName.Length] + name) == d)
            .Take(2).ToList();
        return matches.Count == 1 ? matches[0] : null;
    }

    public DocFile? Find(string relative)
    {
        if (!_byPath.Contains(relative)) return null;
        var candidates = _byPath[relative];
        var exact = candidates.FirstOrDefault(d => d.RelativePath == relative);
        if (exact != null) return exact;
        var aliases = candidates.Where(d => _spelling.MatchesFile(basePath, relative, d.RelativePath)).Take(2).ToList();
        return aliases.Count == 1 ? aliases[0] : null;
    }

    public bool HasDocsPrefix(string root, string relative, string prefix)
    {
        if (relative.StartsWith(prefix, StringComparison.Ordinal)) return true;
        if (!relative.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
        var requested = relative[..(prefix.Length - 1)];
        return Directory.Exists(Path.Combine(root, requested)) && _spelling.SameEntry(root, requested, prefix[..^1]);
    }

    private static ILookup<string, DocFile> IndexByPath(List<DocFile> docs) =>
        docs.ToLookup(d => d.RelativePath, StringComparer.OrdinalIgnoreCase);
}
