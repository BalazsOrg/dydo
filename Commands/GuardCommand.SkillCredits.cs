namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Utils;

/// <summary>
/// The skill-credit nudge (DYD-1852): credits for borrowed material live in <c>third-party-notices/</c>,
/// never in a skill. A write tool call that adds a credit comment to a file under the project's
/// <c>skills/</c> meets a warn, together with the call's new-file nudges: it blocks once and the same
/// write, retried, passes. The file is judged whole: Write's content, Edit's result (the file with its
/// old string replaced) or a Codex apply_patch's lines, each against the text it replaces; a credit
/// counts only where the call adds it more often than it removes it. The path is resolved through
/// every link first, so a write through a skill projection counts, and a file whose real path leaves
/// the project is never read or judged. A credit a shell command writes is not seen here; the
/// repository test over <c>skills/</c> catches it.
/// </summary>
public static partial class GuardCommand
{
    /// <summary>The warn's identity: its pass-through marker is keyed by it, the files and the credits.</summary>
    internal const string SkillCreditKey = "dydo:skill-credit-line";

    private const int SkillCreditExamples = 3;

    // A file larger than this is no skill text: it is not read, and the write is not judged.
    private const long SkillCreditMaxFileBytes = 8 << 20;

    private const int MaxLinkHops = 40;

    /// <summary>Whether one HTML comment credits a source: see <see cref="CreditCommentRegex"/>.</summary>
    internal static bool IsSkillCredit(string comment) =>
        CommentRegex().Match(comment) is { Success: true } match && CreditCommentRegex().IsMatch(Normalized(match.Value));

    /// <summary>The credit comments in a text, each with the line it starts on and its whitespace collapsed.</summary>
    internal static List<(int Line, string Credit)> SkillCredits(string text)
    {
        var found = new List<(int, string)>();
        foreach (Match comment in CommentRegex().Matches(text))
        {
            var normalized = Normalized(comment.Value);
            if (CreditCommentRegex().IsMatch(normalized))
                found.Add((text.AsSpan(0, comment.Index).Count('\n') + 1, normalized));
        }
        return found;
    }

    private static string Normalized(string comment) => WhitespaceRegex().Replace(comment, " ").Trim();

    private static WarnStep? SkillCreditWarn(GuardContext ctx, GuardEnv env)
    {
        if (env.ProjectRoot == null || !IsMutatingCall(ctx.Action, ctx.ToolName) || RealPath(env.ProjectRoot) is not { } root)
            return null;

        var cwd = ctx.Cwd ?? Environment.CurrentDirectory;
        var found = new List<(string Path, string Credit)>();
        foreach (var write in WrittenFiles(ctx))
        {
            if (SkillFile(write.Path, cwd, root) is not { } file)
                continue;
            var existing = ExistingText(file.Real);
            if (existing == null)
                continue;
            var (after, before) = write.Result(existing);
            found.AddRange(AddedCredits(after, before).Select(credit => (file.Relative, credit)));
        }
        found = [.. found.Distinct()];
        if (found.Count == 0)
            return null;

        var examples = string.Join("\n", found.Take(SkillCreditExamples).Select(f => $"    {f.Path}: {f.Credit}"));
        var more = found.Count > SkillCreditExamples ? $"\n    and {found.Count - SkillCreditExamples} more" : "";
        var nudge = new NudgeConfig
        {
            Pattern = SkillCreditKey,
            Severity = "warn",
            Message = "This write puts a credit comment into a skill. An agent reads every line of a skill it loads, so a skill "
                + "carries no credits: put each one in its upstream's file under third-party-notices/ (repository, "
                + "skill, commit, license) and leave it out of the skill.\n" + examples + more,
        };
        var marker = CommandWarnMarkerName(SkillCreditKey, string.Join("\n", found.Select(f => f.Path + "\0" + f.Credit)));
        return new WarnStep(nudge, Match.Empty, marker, "Retry the same write to proceed anyway.");
    }

    /// <summary>One file a call writes; <see cref="Result"/> gives its text after and before, from the file's current text.</summary>
    private sealed record WrittenFile(string Path, Func<string, (string After, string Before)> Result);

    private static IEnumerable<WrittenFile> WrittenFiles(GuardContext ctx)
    {
        if (ctx.ToolName == "apply_patch")
            return PatchedFiles(ctx.BashCommand ?? "");
        if (ctx.FilePath == null || ctx.WrittenText == null)
            return [];
        var written = ctx.WrittenText;
        if (ctx.ReplacedText is not { Length: > 0 } replaced)
            return [new WrittenFile(ctx.FilePath, existing => (written, existing))];
        // An Edit: the file with its old string replaced, or the two strings alone when the file does not hold it.
        return [new WrittenFile(ctx.FilePath, existing => existing.Contains(replaced, StringComparison.Ordinal)
            ? (existing.Replace(replaced, written, StringComparison.Ordinal), existing)
            : (written, replaced))];
    }

    // A Codex patch's files: an Add File section's lines replace the whole file; an Update File
    // section's '+' lines against its '-' lines; a Move to names the file the section lands in.
    private static List<WrittenFile> PatchedFiles(string patch)
    {
        var sections = new List<(string Path, bool Whole, List<string> Added, List<string> Removed)>();
        foreach (var raw in patch.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (PatchHeaderRegex().Match(line) is { Success: true } header)
            {
                var path = header.Groups[2].Value.Trim();
                if (header.Groups[1].Value == "Move to" && sections.Count > 0)
                    sections[^1] = sections[^1] with { Path = path };
                else
                    sections.Add((path, header.Groups[1].Value == "Add File", [], []));
            }
            else if (sections.Count > 0 && line.Length > 0 && line[0] is '+' or '-')
                (line[0] == '+' ? sections[^1].Added : sections[^1].Removed).Add(line[1..]);
        }
        return [.. sections.Select(s => new WrittenFile(s.Path, existing =>
            (string.Join("\n", s.Added), s.Whole ? existing : string.Join("\n", s.Removed))))];
    }

    // The written file's real path and its project-relative form, when it lies under skills/.
    private static (string Real, string Relative)? SkillFile(string path, string cwd, string root)
    {
        var full = PathUtils.CollapseRelativeSegments(Path.Combine(cwd, path));
        if (RealPath(full) is not { } real || ProjectRelativePath(real, root) is not { } relative)
            return null;
        return relative.StartsWith("skills/", StringComparison.Ordinal) ? (real, relative) : null;
    }

    // The path with every link on it resolved, component by component; null when a link cannot be.
    private static string? RealPath(string path, int depth = 0)
    {
        if (depth > MaxLinkHops)
            return null;
        try
        {
            var full = Path.GetFullPath(path);
            var current = Path.GetPathRoot(full)!;
            var hops = depth;
            foreach (var part in full[current.Length..].Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
            {
                var next = Path.Combine(current, part);
                FileSystemInfo info = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
                if (info.LinkTarget != null)
                {
                    if (++hops > MaxLinkHops || info.ResolveLinkTarget(returnFinalTarget: true) is not { } target)
                        return null;
                    next = RealPath(target.FullName, hops);
                    if (next == null)
                        return null;
                }
                current = next;
            }
            return current;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    // The file's current text: empty when it does not exist yet, null when it cannot be judged.
    private static string? ExistingText(string real)
    {
        try
        {
            var file = new FileInfo(real);
            if (!file.Exists)
                return Directory.Exists(real) ? null : "";
            return file.Length <= SkillCreditMaxFileBytes ? File.ReadAllText(real) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // The credits the text after holds more often than the text before.
    private static IEnumerable<string> AddedCredits(string after, string before)
    {
        var held = SkillCredits(before).GroupBy(c => c.Credit).ToDictionary(g => g.Key, g => g.Count());
        return SkillCredits(after).Select(c => c.Credit).GroupBy(c => c).SelectMany(g => g.Skip(held.GetValueOrDefault(g.Key)));
    }

    [GeneratedRegex(@"^\*\*\* (Add File|Update File|Delete File|Move to): (.+)$")]
    private static partial Regex PatchHeaderRegex();

    [GeneratedRegex(@"<!--[\s\S]*?-->")]
    private static partial Regex CommentRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    // A credit comment: a passage adapted, adopted, ported, derived, copied, imported, vendored,
    // borrowed, taken or updated from a repository (owner/name) or a URL; a license named in
    // parentheses; or one that opens with Credit: or Credits:.
    [GeneratedRegex(@"\b(?:adapted|adopted|ported|derived|copied|imported|vendored|borrowed|taken|updated)\b.*?\bfrom\s+(?:https?://|[\w.-]+/[\w.-])"
        + @"|\((?:MIT|Apache[- ]2\.0|BSD[\w.-]*|ISC|MPL[\w.-]*|L?GPL[\w.-]*|AGPL[\w.-]*|EPL[\w.-]*)\)"
        + @"|^<!--\s*credits?\s*:", RegexOptions.IgnoreCase)]
    private static partial Regex CreditCommentRegex();
}
