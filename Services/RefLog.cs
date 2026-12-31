namespace DynaDocs.Services;

internal static class RefLog
{
    private static readonly string[] OwnRefs = ["refs/worktree", "refs/bisect", "refs/rewritten"];

    public static IEnumerable<string> Commits(string directory, string reference)
    {
        var path = SafeDeleteGit.Require(directory, "rev-parse", "--path-format=absolute", "--git-path", "logs/" + reference);
        if (File.Exists(path))
            return File.ReadLines(path, System.Text.Encoding.Latin1).Where(line => line.Length > 0).SelectMany(Sides).Where(Named).Distinct();
        return reference != "HEAD" && SafeDeleteGit.Ref(directory, reference) == null ? []
            : Lines(directory, "reflog", "show", "--format=%H", reference).Distinct();
    }

    public static IEnumerable<(string Name, string Object)> OwnedBy(string directory) =>
        Lines(directory, ["for-each-ref", "--format=%(objectname) %(refname)", .. OwnRefs]).Select(line => line.Split(' ', 2)).Select(words => (words[1], words[0]));

    public static IEnumerable<string> BeforeLastMove(string directory) =>
        SafeDeleteGit.Read(directory, "rev-parse", "--verify", "--quiet", "ORIG_HEAD^{commit}") is { Ok: true } found ? [found.Text.Trim()] : [];

    public static bool Named(string id) => id.Any(digit => digit != '0');

    public static string[] Lines(string directory, params string[] args) =>
        SafeDeleteGit.Require(directory, args).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string[] Sides(string line) => line.Split(' ', 3) is [{ Length: 40 or 64 } before, { Length: 40 or 64 } after, ..]
        ? [before, after] : throw new InvalidDataException("Malformed reflog");
}
