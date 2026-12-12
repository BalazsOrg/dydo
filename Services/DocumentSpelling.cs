namespace DynaDocs.Services;

// Keep directory listings local to one scan. The configured root can itself be an alias.
internal sealed class DocumentSpelling
{
    private readonly Dictionary<string, HashSet<string>> _entries = new(StringComparer.Ordinal);

    public bool MatchesFile(string parent, string requested, string stored) =>
        requested == stored || (requested.Equals(stored, StringComparison.OrdinalIgnoreCase)
            && File.Exists(Path.Combine(parent, requested)) && SameEntry(parent, requested, stored));

    public bool SameEntry(string parent, string requested, string stored)
    {
        var segments = requested.Split('/');
        var names = stored.Split('/');
        for (var i = 0; i < names.Length; i++)
        {
            if (segments[i] != names[i] && Listed(parent, segments[i]) && Listed(parent, names[i]))
                return false;
            parent = Path.Combine(parent, names[i]);
        }
        return true;
    }

    private bool Listed(string parent, string name)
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
