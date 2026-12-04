namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Services;

/// <summary>
/// The skill-credit nudge (DYD-1852): an agent reads every line of a skill it loads, so credits for
/// borrowed material live in <c>third-party-notices/</c>, never in a skill. A <c>git commit</c> whose
/// added lines put a credit line in a file under the repository's <c>skills/</c> meets a warn: it
/// blocks once and the same command, retried, passes. The commit's lines are read offline in the
/// call's directory, or the tree git -C names there: the index, or the working tree against HEAD for
/// -a, --all or pathspecs. State git cannot read finds nothing, so it never warns on its own.
/// </summary>
public static partial class GuardCommand
{
    /// <summary>The warn's identity: its pass-through marker is keyed by it and by the command.</summary>
    internal const string SkillCreditKey = "dydo:skill-credit-line";

    private const int SkillCreditExamples = 3;

    internal static WarnStep? SkillCreditWarn(string command, IReadOnlyList<string>? argv, string? cwd, ShellDialect shell, GuardEnv env)
    {
        var commits = argv != null ? PrCallScanner.FindCommitsInArgv(argv) : PrCallScanner.FindCommits(command, shell);
        if (commits.Count == 0)
            return null;

        var directory = CallDirectory(cwd, env);
        var found = commits
            .SelectMany(commit => AddedSkillCredits(commit.Directory == null ? directory : Path.Combine(directory, commit.Directory), commit.TakesWorkingTree))
            .Distinct()
            .ToList();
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

    // The lines a commit in tree would add under skills/: the index against HEAD, or with the working
    // tree the working tree against HEAD, which falls back to the index before the first commit.
    private static List<(string Path, string Line)> AddedSkillCredits(string tree, bool workingTree)
    {
        string[] options = ["-c", "core.quotePath=false", "diff", "-U0", "--no-color", "--no-ext-diff", "--no-renames"];
        string[] paths = ["--", ":(top)skills/"];
        var diff = workingTree ? GitRunner.Run(tree, [.. options, "HEAD", .. paths]) : null;
        if (diff is not { Ok: true })
            diff = GitRunner.Run(tree, [.. options, "--cached", .. paths]);
        return diff.Ok ? SkillCreditLines(diff.Text) : [];
    }

    /// <summary>The added credit lines in a unified diff, each with the path it lands in.</summary>
    internal static List<(string Path, string Line)> SkillCreditLines(string diff)
    {
        var found = new List<(string, string)>();
        string? path = null;
        foreach (var raw in diff.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.StartsWith("+++ ", StringComparison.Ordinal))
                path = DiffTarget(line[4..]);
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
