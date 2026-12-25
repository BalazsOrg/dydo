namespace DynaDocs.Services;

/// <summary>
/// The commits a ref's log names. Each line names two, before and after, and git's garbage collection keeps both; once older
/// lines have expired, only the first of them may still name a commit. <c>git reflog show</c> prints the second alone, so
/// the file is read, and git is asked only where there is none, as with reftables.
/// </summary>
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

    /// <summary>The refs only this worktree has, with the object each names.</summary>
    public static IEnumerable<(string Name, string Object)> OwnedBy(string directory) =>
        Lines(directory, ["for-each-ref", "--format=%(objectname) %(refname)", .. OwnRefs]).Select(line => line.Split(' ', 2)).Select(words => (words[1], words[0]));

    /// <summary>The commit <c>ORIG_HEAD</c> names here, where a reset or merge started, if it is still there.</summary>
    public static IEnumerable<string> BeforeLastMove(string directory) =>
        SafeDeleteGit.Read(directory, "rev-parse", "--verify", "--quiet", "ORIG_HEAD^{commit}") is { Ok: true } found ? [found.Text.Trim()] : [];

    /// <summary>All zeros stands for no commit.</summary>
    public static bool Named(string id) => id.Any(digit => digit != '0');

    public static string[] Lines(string directory, params string[] args) =>
        SafeDeleteGit.Require(directory, args).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string[] Sides(string line) => line.Split(' ', 3) is [{ Length: 40 or 64 } before, { Length: 40 or 64 } after, ..]
        ? [before, after] : throw new InvalidDataException("Malformed reflog");
}
