namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Utils;

/// <summary>
/// The skill-credit nudge (DYD-1852): an agent reads every line of a skill it loads, so credits for
/// borrowed material live in <c>third-party-notices/</c>, never in a skill. A write tool call that
/// puts a credit line into a file under the project's <c>skills/</c> meets a warn, together with the
/// call's new-file nudges: it blocks once and the same write, retried, passes. The text written is
/// the call's own: Write's content against the file it replaces, Edit's new string against its old
/// one, or a Codex apply_patch's added lines against its removed ones; a credit counts only where it
/// is added more often than removed. A credit a shell command writes is not seen here; the repository
/// test over <c>skills/</c> catches it.
/// </summary>
public static partial class GuardCommand
{
    /// <summary>The warn's identity: its pass-through marker is keyed by it, the file and the lines.</summary>
    internal const string SkillCreditKey = "dydo:skill-credit-line";

    private const int SkillCreditExamples = 3;

    // A file larger than this is no skill text; its replaced content is not read.
    private const long SkillCreditMaxFileBytes = 1 << 20;

    /// <summary>Whether a line credits a source, as a skill must not: see <see cref="SkillCreditRegex"/>.</summary>
    internal static bool IsSkillCredit(string line) => SkillCreditRegex().IsMatch(line);

    private static WarnStep? SkillCreditWarn(GuardContext ctx, GuardEnv env)
    {
        if (env.ProjectRoot == null || !IsMutatingCall(ctx.Action, ctx.ToolName))
            return null;

        var cwd = ctx.Cwd ?? Environment.CurrentDirectory;
        var found = WrittenFiles(ctx)
            .Select(w => (Path: SkillPath(w.Path, cwd, env.ProjectRoot), w.Added, w.Removed))
            .Where(w => w.Path != null)
            .SelectMany(w => AddedCredits(w.Added, w.Removed).Select(line => (Path: w.Path!, Line: line)))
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
            Message = "This write puts a credit line into a skill. An agent reads every line of a skill it loads, so a skill "
                + "carries no credits: put each one in its upstream's file under third-party-notices/ (repository, "
                + "skill, commit, license) and leave the line out of the skill.\n" + examples + more,
        };
        var marker = CommandWarnMarkerName(SkillCreditKey, string.Join("\n", found.Select(f => f.Path + "\0" + f.Line)));
        return new WarnStep(nudge, Match.Empty, marker, "Retry the same write to proceed anyway.");
    }

    // Each file the call writes, with the text it adds and the text it replaces.
    private static IEnumerable<(string Path, string Added, string Removed)> WrittenFiles(GuardContext ctx)
    {
        if (ctx.ToolName == "apply_patch")
            return PatchedFiles(ctx.BashCommand ?? "");
        if (ctx.FilePath == null || ctx.WrittenText == null)
            return [];
        var removed = ctx.ReplacedText ?? ExistingText(ctx.FilePath, ctx.Cwd);
        return [(ctx.FilePath, ctx.WrittenText, removed)];
    }

    private static string ExistingText(string path, string? cwd)
    {
        try
        {
            var file = new FileInfo(Path.Combine(cwd ?? Environment.CurrentDirectory, path));
            return file.Exists && file.LinkTarget == null && file.Length <= SkillCreditMaxFileBytes ? File.ReadAllText(file.FullName) : "";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return "";
        }
    }

    // A Codex patch's files: each Add File or Update File section's '+' lines and '-' lines; a Move
    // to names the file the section's lines land in.
    private static List<(string Path, string Added, string Removed)> PatchedFiles(string patch)
    {
        var files = new List<(string Path, List<string> Added, List<string> Removed)>();
        foreach (var raw in patch.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (PatchHeaderRegex().Match(line) is { Success: true } header)
            {
                if (header.Groups[1].Value == "Move to" && files.Count > 0)
                    files[^1] = (header.Groups[2].Value.Trim(), files[^1].Added, files[^1].Removed);
                else
                    files.Add((header.Groups[2].Value.Trim(), [], []));
            }
            else if (files.Count > 0 && line.Length > 0 && line[0] is '+' or '-')
                (line[0] == '+' ? files[^1].Added : files[^1].Removed).Add(line[1..]);
        }
        return [.. files.Select(f => (f.Path, string.Join("\n", f.Added), string.Join("\n", f.Removed)))];
    }

    // The project-relative path of a written file under skills/, or null.
    private static string? SkillPath(string path, string cwd, string projectRoot)
    {
        var absolute = PathUtils.CollapseRelativeSegments(Path.Combine(cwd, path));
        var relative = ProjectRelativePath(absolute, projectRoot);
        return relative != null && relative.StartsWith("skills/", StringComparison.Ordinal) ? relative : null;
    }

    // The credit lines the added text holds more often than the removed text.
    private static IEnumerable<string> AddedCredits(string added, string removed)
    {
        var before = CreditLines(removed).GroupBy(l => l).ToDictionary(g => g.Key, g => g.Count());
        return CreditLines(added).GroupBy(l => l).SelectMany(g => g.Skip(before.GetValueOrDefault(g.Key)));
    }

    private static IEnumerable<string> CreditLines(string text) =>
        text.Split('\n').Select(l => l.TrimEnd('\r')).Where(IsSkillCredit);

    [GeneratedRegex(@"^\*\*\* (Add File|Update File|Delete File|Move to): (.+)$")]
    private static partial Regex PatchHeaderRegex();

    // An HTML comment that credits a source (adapted, adopted, copied ... from; a license in
    // parentheses; Credit:), or a credits: key, as a SKILL.md frontmatter would carry it.
    [GeneratedRegex(@"<!--(?:(?!-->).)*?\b(?:adapted|adopted|ported|derived|copied|imported|vendored|borrowed|taken|updated)\b(?:(?!-->).)*?\bfrom\b"
        + @"|<!--(?:(?!-->).)*?\((?:MIT|Apache|BSD|ISC|MPL|GPL|LGPL|AGPL|EPL|CC)\b[^)]*\)"
        + @"|<!--\s*credits?\b"
        + @"|^\s*credits\s*:", RegexOptions.IgnoreCase)]
    private static partial Regex SkillCreditRegex();
}
