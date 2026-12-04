namespace DynaDocs.Services;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// The credit lines a command line's commits would add to files under a repository's <c>skills/</c>
/// (DYD-1852), worked out before any of the line runs. The staging calls are taken in line order. For
/// each commit, file by file, the version it takes is the working tree's when an earlier <c>git add</c>
/// on the line, -a, or the commit's own paths stage it, else the index's; a path-limited commit without
/// -i takes only the paths it names that git tracks in the index or HEAD, or an earlier add staged. A
/// path an earlier commit on the line took is skipped until an add stages it again. Git itself matches
/// paths (<c>git ls-files</c>) and produces each version's lines (<c>git diff</c> against HEAD, or the
/// empty tree before the first commit; <c>--no-index</c> for a file outside the index), so encodings,
/// symbolic links and file sizes are read as git commits them, and no link is followed. State git cannot
/// read finds nothing.
/// </summary>
internal static partial class SkillCreditReader
{
    private const string SkillsPathspec = ":(top)skills/";

    // Diff output pinned against configuration: plain a/ b/ prefixes, root-relative paths, no textconv.
    private static readonly string[] Diff =
    [
        "-c", "core.quotePath=false", "diff", "-U0", "--no-color", "--no-ext-diff", "--no-textconv", "--no-renames",
        "--no-relative", "--src-prefix=a/", "--dst-prefix=b/",
    ];

    private sealed class RepositoryState
    {
        public HashSet<string> Staged { get; } = new(StringComparer.Ordinal);

        public HashSet<string> Committed { get; } = new(StringComparer.Ordinal);
    }

    /// <summary>The credit lines, each with its root-relative path; <paramref name="directory"/> is the call's.</summary>
    public static List<(string Path, string Line)> Find(IReadOnlyList<GitStagingCall> calls, string directory)
    {
        var found = new List<(string Path, string Line)>();
        var states = new Dictionary<string, RepositoryState>(StringComparer.Ordinal);
        foreach (var call in calls)
        {
            var tree = call.Directory == null ? directory : Path.Combine(directory, call.Directory);
            if (TopLevel(tree) is not { } top || Pathspecs(tree, call) is not { } paths)
                continue;
            if (!states.TryGetValue(top, out var state))
                states[top] = state = new RepositoryState();

            if (call.Kind == GitStagingKind.Add)
            {
                var matched = Matching(tree, paths, untracked: call.Untracked);
                state.Staged.UnionWith(matched);
                state.Committed.ExceptWith(matched);
                continue;
            }

            var taken = TakenVersions(call, paths, tree, top, state.Staged);
            found.AddRange(taken.Where(t => IsSkillPath(t.Key) && !state.Committed.Contains(t.Key))
                .SelectMany(t => AddedCredits(top, t.Key, t.Value)));
            state.Committed.UnionWith(taken.Keys);
        }
        return [.. found.Distinct()];
    }

    /// <summary>Whether a line credits a source: see <see cref="CreditRegex"/>.</summary>
    public static bool IsCredit(string line) => CreditRegex().IsMatch(line);

    // Each path the commit takes, and whether it takes the working tree's version (else the index's).
    private static Dictionary<string, bool> TakenVersions(GitStagingCall commit, List<string> paths, string tree, string top, HashSet<string> staged)
    {
        var taken = new Dictionary<string, bool>(StringComparer.Ordinal);
        var indexed = Listed(top, ["ls-files", "-z", "--cached", "--full-name", "--", SkillsPathspec]);
        if (paths.Count == 0 || commit.Include)
        {
            foreach (var path in ChangedSkillPaths(top))
                taken[path] = staged.Contains(path) || (commit.All && indexed.Contains(path));
        }
        if (paths.Count > 0)
        {
            var known = Listed(top, ["ls-tree", "-r", "-z", "--name-only", "--full-tree", "HEAD", "--", "skills"]);
            known.UnionWith(indexed);
            known.UnionWith(staged);
            foreach (var path in Matching(tree, paths, untracked: true).Where(known.Contains))
                taken[path] = true;
        }
        return taken;
    }

    private static string? TopLevel(string tree)
    {
        var result = GitRunner.Run(tree, "rev-parse", "--show-toplevel");
        return result.Ok ? Path.GetFullPath(result.Text.Trim()) : null;
    }

    private static HashSet<string> Listed(string tree, string[] arguments)
    {
        var result = GitRunner.Run(tree, arguments);
        return result.Ok ? new HashSet<string>(result.Entries, StringComparer.Ordinal) : [];
    }

    // The skill paths whose index or working tree differs from the base, and the untracked ones.
    private static HashSet<string> ChangedSkillPaths(string top)
    {
        var paths = Listed(top, ["ls-files", "-z", "--others", "--exclude-standard", "--full-name", "--", SkillsPathspec]);
        var against = Base(top);
        paths.UnionWith(Listed(top, ["diff", "--name-only", "-z", "--no-relative", "--no-renames", against, "--", SkillsPathspec]));
        paths.UnionWith(Listed(top, ["diff", "--cached", "--name-only", "-z", "--no-relative", "--no-renames", against, "--", SkillsPathspec]));
        return paths;
    }

    // HEAD, or the empty tree before the first commit.
    private static string Base(string top) =>
        GitRunner.Run(top, "rev-parse", "--verify", "--quiet", "HEAD").Ok
            ? "HEAD"
            : GitRunner.Run(top, "hash-object", "-t", "tree", "--stdin").Text.Trim();

    // The root-relative paths the pathspecs match, as git matches them: tracked files, and untracked
    // unignored ones when asked.
    private static HashSet<string> Matching(string tree, List<string> pathspecs, bool untracked)
    {
        if (pathspecs.Count == 0)
            return [];
        string[] which = untracked ? ["--cached", "--others", "--exclude-standard"] : ["--cached"];
        return Listed(tree, ["ls-files", "-z", "--full-name", .. which, "--", .. pathspecs]);
    }

    // A call's pathspecs: its operands and its pathspec file's entries, read as git reads them. Null
    // when the file cannot be read here (stdin included): the call is then not read at all.
    private static List<string>? Pathspecs(string tree, GitStagingCall call)
    {
        if (call.PathspecFile == null)
            return [.. call.Pathspecs];
        if (call.PathspecFile == "-")
            return null;
        try
        {
            var text = File.ReadAllText(Path.Combine(tree, call.PathspecFile));
            var entries = call.PathspecFileNul
                ? text.Split('\0')
                : text.Split('\n').Select(e => Unquote(e.TrimEnd('\r')));
            return [.. call.Pathspecs, .. entries.Where(e => e.Length > 0)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    // A line-mode pathspec in double quotes is C-quoted, as git writes one: its escapes are bytes.
    private static string Unquote(string entry)
    {
        if (entry.Length < 2 || entry[0] != '"' || entry[^1] != '"')
            return entry;
        var bytes = new List<byte>();
        for (var i = 1; i < entry.Length - 1; i++)
        {
            if (entry[i] != '\\' || i + 1 >= entry.Length - 1)
            {
                bytes.AddRange(Encoding.UTF8.GetBytes(entry[i].ToString()));
                continue;
            }
            i += Escape(entry, i + 1, bytes);
        }
        return Encoding.UTF8.GetString([.. bytes]);
    }

    // Appends the byte an escape after a backslash stands for; returns the characters it used.
    private static int Escape(string entry, int at, List<byte> bytes)
    {
        if (at + 2 < entry.Length && entry[at] is >= '0' and <= '3'
            && entry[at + 1] is >= '0' and <= '7' && entry[at + 2] is >= '0' and <= '7')
        {
            bytes.Add(Convert.ToByte(entry.Substring(at, 3), 8));
            return 3;
        }
        bytes.Add(entry[at] switch
        {
            'a' => 7, 'b' => 8, 'f' => 12, 'n' => 10, 'r' => 13, 't' => 9, 'v' => 11,
            _ => (byte)entry[at],
        });
        return 1;
    }

    // The credit lines the taken version adds to the base's version of the path.
    private static IEnumerable<(string Path, string Line)> AddedCredits(string top, string path, bool fromWorkingTree)
    {
        var against = Base(top);
        var spec = ":(top)" + path;
        IEnumerable<string> added;
        if (!fromWorkingTree)
            added = AddedLines(GitRunner.Run(top, [.. Diff, "--cached", against, "--", spec]));
        else if (GitRunner.Run(top, "ls-files", "--error-unmatch", "--", spec).Ok)
            added = AddedLines(GitRunner.Run(top, [.. Diff, against, "--", spec]));
        else
            added = OutsideIndexLines(top, path, against);
        return added.Where(IsCredit).Select(line => (path, line));
    }

    // A file outside the index (untracked, or removed from it and recreated): its lines from git's
    // no-index diff, which reads a symbolic link as its target name, less the lines the base holds.
    private static IEnumerable<string> OutsideIndexLines(string top, string path, string against)
    {
        var lines = AddedLines(GitRunner.Run(top, [.. Diff, "--no-index", "--", "/dev/null", path]));
        var before = GitRunner.Run(top, "cat-file", "blob", $"{against}:{path}");
        if (!before.Ok)
            return lines;
        var held = before.Text.Split('\n').Select(l => l.TrimEnd('\r')).GroupBy(l => l).ToDictionary(g => g.Key, g => g.Count());
        return lines.GroupBy(l => l).SelectMany(g => g.Skip(held.GetValueOrDefault(g.Key)));
    }

    // The added lines of a -U0 diff: '+' lines inside hunks. A no-index diff exits 1 when files differ.
    private static List<string> AddedLines(GitResult diff)
    {
        var lines = new List<string>();
        if (diff.ExitCode is not (0 or 1))
            return lines;
        var inHunk = false;
        foreach (var raw in diff.Text.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.StartsWith("diff ", StringComparison.Ordinal))
                inHunk = false;
            else if (line.StartsWith("@@", StringComparison.Ordinal))
                inHunk = true;
            else if (inHunk && line.StartsWith('+'))
                lines.Add(line[1..]);
        }
        return lines;
    }

    private static bool IsSkillPath(string path) => path.StartsWith("skills/", StringComparison.Ordinal);

    // An HTML comment that credits a source (adapted, adopted, copied ... from; a license in
    // parentheses; Credit:), or a credits: key, as a SKILL.md frontmatter would carry it.
    [GeneratedRegex(@"<!--(?:(?!-->).)*?\b(?:adapted|adopted|ported|derived|copied|imported|vendored|borrowed|taken|updated)\b(?:(?!-->).)*?\bfrom\b"
        + @"|<!--(?:(?!-->).)*?\((?:MIT|Apache|BSD|ISC|MPL|GPL|LGPL|AGPL|EPL|CC)\b[^)]*\)"
        + @"|<!--\s*credits?\b"
        + @"|^\s*credits\s*:", RegexOptions.IgnoreCase)]
    private static partial Regex CreditRegex();
}
