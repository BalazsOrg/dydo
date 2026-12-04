namespace DynaDocs.Services;

using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// The credit lines a command line's commits would add to files under a repository's <c>skills/</c>
/// (DYD-1852), worked out before any of the line runs. Instead of modelling git's staging rules, it
/// replays the line's <c>git add</c> and <c>git commit</c> calls, in order, on a temporary copy of each
/// repository's index (<c>GIT_INDEX_FILE</c>), so git itself decides what each commit takes: an add
/// stages into the copy; a commit takes the copy, after -a (<c>git add -u</c>) or -i; a path-limited
/// commit takes the previous commit's tree plus the paths git knows from the index or that tree
/// (<c>git ls-files --with-tree</c>), staged literally. Each commit's tree is compared with the previous
/// one (<c>git diff --cached --text</c>, HEAD or the empty tree first), and a credit counts only where
/// its additions outnumber its deletions. Replaying writes git objects, as the real commands then do,
/// and never touches the real index. A call whose selection a person makes at the terminal, or whose
/// pathspec list comes from stdin, is not replayed. State git cannot read finds nothing.
/// </summary>
internal static partial class SkillCreditReader
{
    private const string SkillsPathspec = ":(top)skills/";

    // Diff output pinned against configuration: plain a/ b/ prefixes, root-relative paths, text always.
    private static readonly string[] Diff =
    [
        "-c", "core.quotePath=false", "diff", "--cached", "--text", "-U0", "--no-color", "--no-ext-diff", "--no-textconv",
        "--no-renames", "--no-relative", "--src-prefix=a/", "--dst-prefix=b/",
    ];

    /// <summary>The credit lines, each with its root-relative path; <paramref name="directory"/> is the call's.</summary>
    public static List<(string Path, string Line)> Find(IReadOnlyList<GitStagingCall> calls, string directory)
    {
        var found = new List<(string Path, string Line)>();
        var replays = new Dictionary<string, Replay?>(StringComparer.Ordinal);
        try
        {
            foreach (var call in calls.Where(c => !c.Interactive && c.PathspecFile != "-"))
            {
                var tree = call.Directory == null ? directory : Path.Combine(directory, call.Directory);
                if (TopLevel(tree) is not { } top)
                    continue;
                if (!replays.TryGetValue(top, out var replay))
                    replays[top] = replay = Replay.Start(tree);
                if (replay == null)
                    continue;
                if (call.Kind == GitStagingKind.Add)
                    replay.Add(tree, call);
                else
                    found.AddRange(replay.Commit(tree, call));
            }
        }
        finally
        {
            foreach (var replay in replays.Values)
                replay?.Dispose();
        }
        return [.. found.Distinct()];
    }

    /// <summary>Whether a line credits a source: see <see cref="CreditRegex"/>.</summary>
    public static bool IsCredit(string line) => CreditRegex().IsMatch(line);

    private static string? TopLevel(string tree)
    {
        var result = GitRunner.Run(tree, "rev-parse", "--show-toplevel");
        return result.Ok ? Path.GetFullPath(result.Text.Trim()) : null;
    }

    /// <summary>One repository's replay: its temporary index and the tree the next commit builds on.</summary>
    private sealed class Replay : IDisposable
    {
        private readonly DirectoryInfo _scratch;
        private readonly string _index;
        private string _base;

        private Replay(DirectoryInfo scratch, string index, string baseTree)
        {
            _scratch = scratch;
            _index = index;
            _base = baseTree;
        }

        public static Replay? Start(string tree)
        {
            var head = GitRunner.Run(tree, "rev-parse", "--verify", "--quiet", "HEAD^{tree}");
            var baseTree = head.Ok ? head.Text.Trim() : GitRunner.Run(tree, "hash-object", "-t", "tree", "--stdin").Text.Trim();
            var indexPath = GitRunner.Run(tree, "rev-parse", "--git-path", "index");
            if (baseTree.Length == 0 || !indexPath.Ok)
                return null;

            var scratch = Directory.CreateTempSubdirectory("dydo-skill-credit-");
            var index = Path.Combine(scratch.FullName, "index");
            var real = Path.GetFullPath(Path.Combine(tree, indexPath.Text.Trim()));
            try
            {
                if (File.Exists(real))
                    File.Copy(real, index);
            }
            catch (IOException)
            {
                scratch.Delete(recursive: true);
                return null;
            }
            return new Replay(scratch, index, baseTree);
        }

        public void Add(string tree, GitStagingCall add)
        {
            List<string> args = ["add", "--ignore-errors"];
            if (!add.Untracked)
                args.Add("-u");
            if (add.Force)
                args.Add("-f");
            Run(_index, tree, [.. args, .. PathspecArguments(add)]);
        }

        public List<(string Path, string Line)> Commit(string tree, GitStagingCall commit)
        {
            var index = _index;
            if (commit.All)
                Run(_index, tree, "add", "-u", "--", ":/");
            if (Pathspecs(tree, commit) is not { } pathspecs)
                return [];
            if (pathspecs.Count > 0)
            {
                var known = KnownPaths(tree, pathspecs);
                StageLiterally(_index, tree, known);
                if (!commit.Include)
                {
                    index = Path.Combine(_scratch.FullName, "partial");
                    File.Delete(index);
                    Run(index, tree, "read-tree", _base);
                    StageLiterally(index, tree, known);
                }
            }

            var credits = AddedCredits(Run(index, tree, [.. Diff, _base, "--", SkillsPathspec]));
            var written = Run(index, tree, "write-tree");
            if (written.Ok)
                _base = written.Text.Trim();
            return credits;
        }

        // A commit's pathspecs, its operands and its list's entries; an empty list names none. Null
        // when its list cannot be read here.
        private static List<string>? Pathspecs(string tree, GitStagingCall commit)
        {
            if (commit.PathspecFile == null)
                return [.. commit.Pathspecs];
            return PathspecFileEntries(tree, commit) is { } entries ? [.. commit.Pathspecs, .. entries] : null;
        }

        // The root-relative paths a path-limited commit takes: those its pathspecs match in the index
        // or the previous commit's tree, as git commit lists them.
        private List<string> KnownPaths(string tree, List<string> pathspecs)
        {
            var listed = Run(_index, tree, ["ls-files", "-z", "--full-name", "--cached", $"--with-tree={_base}", "--", .. pathspecs]);
            return listed.Ok ? [.. listed.Entries.Distinct()] : [];
        }

        private void StageLiterally(string index, string tree, List<string> paths)
        {
            if (paths.Count > 0)
                Run(index, tree, ["add", "--ignore-errors", "-A", "-f", "--", .. paths.Select(p => ":(top,literal)" + p)]);
        }

        private static GitResult Run(string index, string tree, params string[] args) =>
            GitRunner.RunIsolated(tree, new Dictionary<string, string> { ["GIT_INDEX_FILE"] = index }, args);

        public void Dispose()
        {
            try { _scratch.Delete(recursive: true); }
            catch (IOException) { /* A leftover scratch folder in the temp directory harms nothing. */ }
            catch (UnauthorizedAccessException) { /* Same. */ }
        }
    }

    // An add's pathspec arguments, passed to git as written.
    private static List<string> PathspecArguments(GitStagingCall call)
    {
        List<string> args = [];
        if (call.PathspecFile != null)
        {
            args.Add("--pathspec-from-file=" + call.PathspecFile);
            if (call.PathspecFileNul)
                args.Add("--pathspec-file-nul");
        }
        if (call.Pathspecs.Count > 0)
            args.AddRange(["--", .. call.Pathspecs]);
        return args;
    }

    // A commit's pathspec file, read as git reads it: NUL-separated, or lines with C-quoting. Null
    // when it cannot be read here.
    private static List<string>? PathspecFileEntries(string tree, GitStagingCall call)
    {
        try
        {
            var text = File.ReadAllText(Path.Combine(tree, call.PathspecFile!));
            var entries = call.PathspecFileNul
                ? text.Split('\0')
                : text.Split('\n').Select(e => Unquote(e.TrimEnd('\r')));
            return [.. entries.Where(e => e.Length > 0)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    // A line in double quotes is C-quoted, as git writes one: its escapes are bytes, its other text UTF-8.
    private static string Unquote(string entry)
    {
        if (entry.Length < 2 || entry[0] != '"' || entry[^1] != '"')
            return entry;
        var bytes = new List<byte>();
        var plain = new StringBuilder();
        for (var i = 1; i < entry.Length - 1; i++)
        {
            if (entry[i] != '\\' || i + 1 >= entry.Length - 1)
            {
                plain.Append(entry[i]);
                continue;
            }
            bytes.AddRange(Encoding.UTF8.GetBytes(plain.ToString()));
            plain.Clear();
            i += Escape(entry, i + 1, bytes);
        }
        bytes.AddRange(Encoding.UTF8.GetBytes(plain.ToString()));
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
        bytes.AddRange(entry[at] switch
        {
            'a' => [7], 'b' => [8], 'f' => [12], 'n' => [10], 'r' => [13], 't' => [9], 'v' => [11],
            _ => Encoding.UTF8.GetBytes(entry[at].ToString()),
        });
        return 1;
    }

    // The credit lines a -U0 diff adds to skill files: per file, a credit counts as often as its
    // additions outnumber its deletions, so a line only moved or re-terminated is no addition.
    private static List<(string Path, string Line)> AddedCredits(GitResult diff)
    {
        var tally = new Dictionary<(string Path, string Line), int>();
        string? path = null;
        var inHunk = false;
        foreach (var raw in diff.Ok ? diff.Text.Split('\n') : [])
        {
            var line = raw.TrimEnd('\r');
            if (line.StartsWith("diff ", StringComparison.Ordinal))
                (path, inHunk) = (null, false);
            else if (!inHunk && line.StartsWith("+++ b/", StringComparison.Ordinal))
                path = line["+++ b/".Length..];
            else if (line.StartsWith("@@", StringComparison.Ordinal))
                inHunk = true;
            else if (inHunk && path != null && line.Length > 0 && line[0] is '+' or '-' && IsCredit(line[1..]))
                tally[(path, line[1..])] = tally.GetValueOrDefault((path, line[1..])) + (line[0] == '+' ? 1 : -1);
        }
        return [.. tally.Where(t => t.Value > 0 && t.Key.Path.StartsWith("skills/", StringComparison.Ordinal))
            .SelectMany(t => Enumerable.Repeat(t.Key, t.Value))];
    }

    // An HTML comment that credits a source (adapted, adopted, copied ... from; a license in
    // parentheses; Credit:), or a credits: key, as a SKILL.md frontmatter would carry it.
    [GeneratedRegex(@"<!--(?:(?!-->).)*?\b(?:adapted|adopted|ported|derived|copied|imported|vendored|borrowed|taken|updated)\b(?:(?!-->).)*?\bfrom\b"
        + @"|<!--(?:(?!-->).)*?\((?:MIT|Apache|BSD|ISC|MPL|GPL|LGPL|AGPL|EPL|CC)\b[^)]*\)"
        + @"|<!--\s*credits?\b"
        + @"|^\s*credits\s*:", RegexOptions.IgnoreCase)]
    private static partial Regex CreditRegex();
}
