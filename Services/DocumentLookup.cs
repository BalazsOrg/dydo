namespace DynaDocs.Services;

using DynaDocs.Models;

internal sealed class DocumentLookup(List<DocFile> docs, string basePath)
{
    private readonly ILookup<string, DocFile> _byPath = docs.ToLookup(d => d.RelativePath, StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HashSet<string>> _entries = new(StringComparer.Ordinal);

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
        if (!File.Exists(Path.Combine(basePath, relative))) return null;

        // An existing spelling can also be a different file omitted from this scan.
        var aliases = candidates.Where(d => SameEntry(basePath, relative, d.RelativePath)).Take(2).ToList();
        return aliases.Count == 1 ? aliases[0] : null;
    }

    public bool HasDocsPrefix(string root, string relative, string prefix)
    {
        if (relative.StartsWith(prefix, StringComparison.Ordinal)) return true;
        if (!relative.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
        var requested = relative[..(prefix.Length - 1)];
        return Directory.Exists(Path.Combine(root, requested)) && SameEntry(root, requested, prefix[..^1]);
    }

    private bool SameEntry(string parent, string requested, string stored)
    {
        var segments = requested.Split('/');
        var names = stored.Split('/');
        for (var i = 0; i < names.Length; i++)
        {
            if (segments[i] != names[i] && ListedSeparately(parent, segments[i]))
                return false;
            parent = Path.Combine(parent, names[i]);
        }
        return true;
    }

    private bool ListedSeparately(string parent, string name)
    {
        if (!_entries.TryGetValue(parent, out var names))
        {
            names = Directory.EnumerateFileSystemEntries(parent)
                .Select(path => Path.GetFileName(path)).ToHashSet(StringComparer.Ordinal);
            _entries.Add(parent, names);
        }
        return names.Contains(name);
    }
}
