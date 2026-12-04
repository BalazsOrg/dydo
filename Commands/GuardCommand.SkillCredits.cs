namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Services;

/// <summary>
/// The skill-credit nudge (DYD-1852): an agent reads every line of a skill it loads, so credits for
/// borrowed material live in <c>third-party-notices/</c>, never in a skill. A <c>git commit</c> whose
/// added lines put a credit line in a file under the repository's <c>skills/</c> meets a warn: it
/// blocks once and the same command, retried, passes. What the commit takes is read offline, in the
/// call's directory or the tree git -C names there, before any of the line runs: the index; with -a or
/// --all the tracked working tree; with pathspecs (and no -i) only the working tree they name, an
/// untracked file included; and the paths each earlier <c>git add</c> on the line in the same
/// repository stages. State git cannot read finds nothing, so it never warns on its own.
/// </summary>
public static partial class GuardCommand
{
    /// <summary>The warn's identity: its pass-through marker is keyed by it and by the command.</summary>
    internal const string SkillCreditKey = "dydo:skill-credit-line";

    private const int SkillCreditExamples = 3;

    // An untracked file larger than this is no skill text; it is not read.
    private const long SkillCreditMaxFileBytes = 1 << 20;

    // Diff output pinned against configuration: plain a/ b/ prefixes, root-relative paths, no textconv.
    private static readonly string[] SkillCreditDiff =
    [
        "-c", "core.quotePath=false", "diff", "-U0", "--no-color", "--no-ext-diff", "--no-textconv", "--no-renames",
        "--no-relative", "--src-prefix=a/", "--dst-prefix=b/",
    ];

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

    // The credit lines one commit would add: what it takes from the index and working tree, and what
    // the adds before it on the line, in the same repository, stage first.
    private static List<(string Path, string Line)> CommitCredits(GitStagingCall commit, IEnumerable<GitStagingCall> adds, string directory)
    {
        var tree = StagingTree(commit, directory);
        var top = TopLevel(tree);
        if (top == null)
            return [];
        if (commit.Pathspecs.Count > 0 && !commit.Include)
            return WorkingTreeCredits(tree, top, commit.Pathspecs, untracked: true);

        var found = IndexCredits(tree);
        if (commit.All)
            found.AddRange(WorkingTreeCredits(tree, top, [":/"], untracked: false));
        if (commit.Include)
            found.AddRange(WorkingTreeCredits(tree, top, commit.Pathspecs, untracked: false));
        foreach (var add in adds)
        {
            var addTree = StagingTree(add, directory);
            if (TopLevel(addTree) == top)
                found.AddRange(WorkingTreeCredits(addTree, top, add.Pathspecs, add.Untracked));
        }
        return found;
    }

    private static string StagingTree(GitStagingCall call, string directory) =>
        call.Directory == null ? directory : Path.Combine(directory, call.Directory);

    private static string? TopLevel(string tree)
    {
        var result = GitRunner.Run(tree, "rev-parse", "--show-toplevel");
        return result.Ok ? Path.GetFullPath(result.Text.Trim()) : null;
    }

    private static List<(string Path, string Line)> IndexCredits(string tree)
    {
        var diff = GitRunner.Run(tree, [.. SkillCreditDiff, "--cached", "--", ":(top)skills/"]);
        return diff.Ok ? SkillCreditLines(diff.Text) : [];
    }

    // The working tree the pathspecs name, against HEAD; before the first commit, the index and the
    // working tree against it. With untracked, the untracked files they name, read whole.
    private static List<(string Path, string Line)> WorkingTreeCredits(string tree, string top, IReadOnlyList<string> pathspecs, bool untracked)
    {
        var diff = GitRunner.Run(tree, [.. SkillCreditDiff, "HEAD", "--", .. pathspecs]);
        var text = diff.Ok
            ? diff.Text
            : GitRunner.Run(tree, [.. SkillCreditDiff, "--cached", "--", .. pathspecs]).Text
                + "\n" + GitRunner.Run(tree, [.. SkillCreditDiff, "--", .. pathspecs]).Text;
        var found = SkillCreditLines(text);
        if (untracked)
            found.AddRange(UntrackedCredits(tree, top, pathspecs));
        return found;
    }

    private static IEnumerable<(string Path, string Line)> UntrackedCredits(string tree, string top, IReadOnlyList<string> pathspecs)
    {
        var listed = GitRunner.Run(tree, ["ls-files", "-z", "--others", "--exclude-standard", "--full-name", "--", .. pathspecs]);
        if (!listed.Ok)
            yield break;
        foreach (var path in listed.Entries.Where(IsSkillPath))
        {
            var file = new FileInfo(Path.Combine(top, path));
            if (!file.Exists || file.Length > SkillCreditMaxFileBytes)
                continue;
            foreach (var line in File.ReadLines(file.FullName).Where(l => SkillCreditRegex().IsMatch(l)))
                yield return (path, line);
        }
    }

    private static bool IsSkillPath(string path) => path.StartsWith("skills/", StringComparison.Ordinal);

    /// <summary>The added credit lines in a unified diff under skills/, each with the path it lands in.</summary>
    internal static List<(string Path, string Line)> SkillCreditLines(string diff)
    {
        var found = new List<(string, string)>();
        string? path = null;
        foreach (var raw in diff.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.StartsWith("+++ ", StringComparison.Ordinal))
                path = DiffTarget(line[4..]) is { } target && IsSkillPath(target) ? target : null;
            else if (path != null && line.StartsWith('+') && SkillCreditRegex().IsMatch(line[1..]))
                found.Add((path, line[1..]));
        }
        return found;
    }

    // A "+++" header's file: "b/<path>", quoted when git escapes it; /dev/null for a deletion.
    private static string? DiffTarget(string header)
    {
        var target = header.Trim('"');
        return target.StartsWith("b/", StringComparison.Ordinal) ? target[2..] : null;
    }

    // An HTML comment that credits a source (adapted, adopted, copied ... from; a license in
    // parentheses; Credit:), or a credits: key, as a SKILL.md frontmatter would carry it.
    [GeneratedRegex(@"<!--(?:(?!-->).)*?\b(?:adapted|adopted|ported|derived|copied|imported|vendored|borrowed|taken|updated)\b(?:(?!-->).)*?\bfrom\b"
        + @"|<!--(?:(?!-->).)*?\((?:MIT|Apache|BSD|ISC|MPL|GPL|LGPL|AGPL|EPL|CC)\b[^)]*\)"
        + @"|<!--\s*credits?\b"
        + @"|^\s*credits\s*:", RegexOptions.IgnoreCase)]
    private static partial Regex SkillCreditRegex();
}
