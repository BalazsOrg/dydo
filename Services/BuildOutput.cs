namespace DynaDocs.Services;

/// <summary>
/// Which folders of <paramref name="worktree"/> are build output, which can be made again: one named <c>bin</c>, <c>obj</c>,
/// <c>node_modules</c> or <c>.vs</c>, in any case, that git ignores as a folder and that holds nothing tracked. The name alone
/// says nothing: a <c>bin</c> with scripts of the user's is source, and so is what lies ignored beside them.
/// </summary>
internal sealed class BuildOutput(string worktree)
{
    private static readonly string[] Names = ["bin", "obj", "node_modules", ".vs"];

    private readonly Dictionary<string, bool> _known = new(StringComparer.Ordinal);

    /// <summary>Whether <paramref name="folder"/>, worktree-relative with a trailing slash, is build output itself.</summary>
    public bool Is(string folder)
    {
        if (!Names.Contains(folder.TrimEnd('/').Split('/')[^1], StringComparer.OrdinalIgnoreCase))
            return false;
        if (!_known.TryGetValue(folder, out var known))
            _known[folder] = known = GitRunner.Run(worktree, "check-ignore", "--quiet", "--no-index", "--", "./" + folder).Ok
                && GitRunner.Run(worktree, "--literal-pathspecs", "ls-files", "-z", "--", folder) is { Ok: true, Output.Length: 0 };
        return known;
    }

    /// <summary>The first folder of <paramref name="path"/> below its first <paramref name="start"/> characters that is build output, or null.</summary>
    public string? Around(string path, int start)
    {
        for (var end = path.IndexOf('/', start); end >= 0; end = path.IndexOf('/', end + 1))
            if (Is(path[..(end + 1)]))
                return path[..(end + 1)];
        return null;
    }
}
