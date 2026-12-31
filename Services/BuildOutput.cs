namespace DynaDocs.Services;

internal sealed class BuildOutput(string worktree)
{
    private static readonly string[] Names = ["bin", "obj", "node_modules", ".vs"];

    private readonly Dictionary<string, bool> _known = new(StringComparer.Ordinal);

    public bool Is(string folder)
    {
        if (!folder.EndsWith('/') || !Names.Contains(folder.TrimEnd('/').Split('/')[^1], StringComparer.OrdinalIgnoreCase))
            return false;
        if (!_known.TryGetValue(folder, out var known))
            _known[folder] = known = GitRunner.Run(worktree, "check-ignore", "--quiet", "--no-index", "--", "./" + folder).Ok
                && GitRunner.Run(worktree, "--literal-pathspecs", "ls-files", "-z", "--", folder.TrimEnd('/')) is { Ok: true, Output.Length: 0 };
        return known;
    }

    public string? Around(string path, int start)
    {
        for (var end = path.IndexOf('/', start); end >= 0; end = path.IndexOf('/', end + 1))
            if (Is(path[..(end + 1)]))
                return path[..(end + 1)];
        return null;
    }
}
