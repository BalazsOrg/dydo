namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Services;

/// <summary>
/// The skill-credit nudge (DYD-1852): an agent reads every line of a skill it loads, so credits for
/// borrowed material live in <c>third-party-notices/</c>, never in a skill. A <c>git commit</c> that
/// would add a credit line to a file under the repository's <c>skills/</c> meets a warn: it blocks once
/// and the same command, retried, passes. The hook runs before any of the line does, so it works out
/// offline, file by file, which version each commit takes: the working tree's when an earlier
/// <c>git add</c> on the line, -a, or the commit's own paths stage it, else the index's; a path-limited
/// commit without -i takes only its paths. Paths are matched by git itself (<c>git ls-files</c>). That
/// version's lines are compared with HEAD's; a symbolic link's content is its target name, as git
/// stages it. State git cannot read finds nothing, so it never warns on its own.
/// </summary>
public static partial class GuardCommand
{
    /// <summary>The warn's identity: its pass-through marker is keyed by it and by the command.</summary>
    internal const string SkillCreditKey = "dydo:skill-credit-line";

    private const int SkillCreditExamples = 3;

    // A working-tree file larger than this is no skill text; it is not read.
    private const long SkillCreditMaxFileBytes = 1 << 20;

    private const string SkillsPathspec = ":(top)skills/";

    internal static WarnStep? SkillCreditWarn(string command, IReadOnlyList<string>? argv, string? cwd, ShellDialect shell, GuardEnv env)
    {
        var calls = argv != null ? PrCallScanner.FindStagingCallsInArgv(argv) : PrCallScanner.FindStagingCalls(command, shell);
        if (!calls.Any(c => c.Kind == GitStagingKind.Commit))
            return null;

        var directory = CallDirectory(cwd, env);
        var found = new List<(string Path, string Line)>();
        for (var i = 0; i < calls.Count; i++)
        {
            if (calls[i].Kind == GitStagingKind.Commit)
                found.AddRange(CommitCredits(calls[i], calls.Take(i).Where(c => c.Kind == GitStagingKind.Add), directory));
        }
        found = [.. found.Distinct()];
        if (found.Count == 0)
            return null;

        var examples = string.Join("\n", found.Take(SkillCreditExamples).Select(f => $"    {f.Path}: {f.Line.Trim()}"));
        var more = found.Count > SkillCreditExamples ? $"\n    and {found.Count - SkillCreditExamples} more" : "";
        var nudge = new NudgeConfig
        {
            Pattern = SkillCreditKey,
            Severity = "warn",
            Message = "This commit adds a credit line to a skill. An agent reads every line of a skill it loads, so a skill "
                + "carries no credits: put each one in its upstream's file under third-party-notices/ (repository, "
                + "skill, commit, license) and delete the line from the skill.\n" + examples + more,
        };
        return new WarnStep(nudge, Match.Empty, CommandWarnMarkerName(SkillCreditKey, command),
            "Run the same command again to proceed anyway.");
    }

    // The credit lines one commit would add, from the version of each skill file it takes.
    private static List<(string Path, string Line)> CommitCredits(GitStagingCall commit, IEnumerable<GitStagingCall> adds, string directory)
    {
        var tree = StagingTree(commit, directory);
        var top = TopLevel(tree);
        if (top == null)
            return [];

        // Root-relative paths the line stages from the working tree before this commit runs.
        var staged = new HashSet<string>(StringComparer.Ordinal);
        foreach (var add in adds)
        {
            var addTree = StagingTree(add, directory);
            if (TopLevel(addTree) == top)
                staged.UnionWith(Matching(addTree, add, untracked: add.Untracked));
        }

        return [.. TakenVersions(commit, tree, top, staged)
            .Where(taken => IsSkillPath(taken.Key))
            .SelectMany(taken => AddedCredits(top, taken.Key, taken.Value))];
    }

    // Each path the commit takes, and whether it takes the working tree's version (else the index's).
    private static Dictionary<string, bool> TakenVersions(GitStagingCall commit, string tree, string top, HashSet<string> staged)
    {
        var taken = new Dictionary<string, bool>(StringComparer.Ordinal);
        if (!commit.NamesPaths || commit.Include)
        {
            var tracked = commit.All ? Listed(top, ["ls-files", "-z", "--cached", "--full-name", "--", SkillsPathspec]) : [];
            foreach (var path in ChangedSkillPaths(top))
                taken[path] = staged.Contains(path) || tracked.Contains(path);
        }
        if (commit.NamesPaths)
        {
            // The commit's own paths, as tracked when it runs: the index, plus what the line added.
            var named = Matching(tree, commit, untracked: true);
            var trackedNow = Listed(top, ["ls-files", "-z", "--cached", "--full-name", "--", SkillsPathspec]);
            foreach (var path in named.Where(p => trackedNow.Contains(p) || staged.Contains(p)))
                taken[path] = true;
        }
        return taken;
    }

    private static string StagingTree(GitStagingCall call, string directory) =>
        call.Directory == null ? directory : Path.Combine(directory, call.Directory);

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

    // The skill paths whose index or working tree differs from HEAD, and the untracked ones; before
    // the first commit, every indexed skill path.
    private static HashSet<string> ChangedSkillPaths(string top)
    {
        var paths = Listed(top, ["ls-files", "-z", "--others", "--exclude-standard", "--full-name", "--", SkillsPathspec]);
        var head = GitRunner.Run(top, "rev-parse", "--verify", "--quiet", "HEAD").Ok;
        if (!head)
        {
            paths.UnionWith(Listed(top, ["ls-files", "-z", "--cached", "--full-name", "--", SkillsPathspec]));
            return paths;
        }
        paths.UnionWith(Listed(top, ["diff", "--name-only", "-z", "--no-relative", "--no-renames", "HEAD", "--", SkillsPathspec]));
        paths.UnionWith(Listed(top, ["diff", "--cached", "--name-only", "-z", "--no-relative", "--no-renames", "--", SkillsPathspec]));
        return paths;
    }

    // The root-relative paths a call's pathspecs match, as git matches them: tracked files, and
    // untracked unignored ones when asked. A pathspec file is read as git reads it, NUL- or
    // line-separated; one that cannot be read, or stdin, names nothing.
    private static HashSet<string> Matching(string tree, GitStagingCall call, bool untracked)
    {
        var pathspecs = call.Pathspecs.Concat(PathspecFileEntries(tree, call)).ToList();
        if (pathspecs.Count == 0)
            return [];
        string[] which = untracked ? ["--cached", "--others", "--exclude-standard"] : ["--cached"];
        return Listed(tree, ["ls-files", "-z", "--full-name", .. which, "--", .. pathspecs]);
    }

    private static IEnumerable<string> PathspecFileEntries(string tree, GitStagingCall call)
    {
        if (call.PathspecFile is null or "-")
            return [];
        try
        {
            var text = File.ReadAllText(Path.Combine(tree, call.PathspecFile));
            return text.Split(call.PathspecFileNul ? '\0' : '\n').Select(e => e.TrimEnd('\r')).Where(e => e.Length > 0);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return [];
        }
    }

    // The credit lines the taken version has more often than HEAD's version of the path.
    private static IEnumerable<(string Path, string Line)> AddedCredits(string top, string path, bool fromWorkingTree)
    {
        var after = fromWorkingTree ? WorkingTreeText(top, path) : Blob(top, ":" + path);
        var credits = CreditLines(after);
        if (credits.Count == 0)
            return [];
        var before = CreditLines(Blob(top, "HEAD:" + path)).GroupBy(l => l).ToDictionary(g => g.Key, g => g.Count());
        return credits.GroupBy(l => l)
            .SelectMany(g => g.Skip(before.GetValueOrDefault(g.Key)))
            .Select(line => (path, line));
    }

    private static List<string> CreditLines(string text) =>
        [.. text.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => SkillCreditRegex().IsMatch(l))];

    private static string Blob(string top, string revision)
    {
        var result = GitRunner.Run(top, "cat-file", "blob", revision);
        return result.Ok ? result.Text : "";
    }

    // The working-tree version git would stage: a link's target name, a regular file's text.
    private static string WorkingTreeText(string top, string path)
    {
        try
        {
            var file = new FileInfo(Path.Combine(top, path));
            if (file.LinkTarget is { } target)
                return target;
            return file.Exists && file.Length <= SkillCreditMaxFileBytes ? File.ReadAllText(file.FullName) : "";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return "";
        }
    }

    private static bool IsSkillPath(string path) => path.StartsWith("skills/", StringComparison.Ordinal);

    // An HTML comment that credits a source (adapted, adopted, copied ... from; a license in
    // parentheses; Credit:), or a credits: key, as a SKILL.md frontmatter would carry it.
    [GeneratedRegex(@"<!--(?:(?!-->).)*?\b(?:adapted|adopted|ported|derived|copied|imported|vendored|borrowed|taken|updated)\b(?:(?!-->).)*?\bfrom\b"
        + @"|<!--(?:(?!-->).)*?\((?:MIT|Apache|BSD|ISC|MPL|GPL|LGPL|AGPL|EPL|CC)\b[^)]*\)"
        + @"|<!--\s*credits?\b"
        + @"|^\s*credits\s*:", RegexOptions.IgnoreCase)]
    private static partial Regex SkillCreditRegex();
}
