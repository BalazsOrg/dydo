namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Services;

/// <summary>
/// The skill-credit nudge (DYD-1852, DYD-1871): credits for borrowed material live in
/// <c>third-party-notices/</c>, never in a skill. A Write or Edit that adds a credit comment
/// (<see cref="SkillCreditComments"/>) to a file under the project's <c>skills/</c> meets a warn,
/// together with the call's new-file nudges: it blocks once and the same write, retried, passes. The
/// file is judged on the text the call leaves (Write's content, or the file with the Edit's old string
/// replaced) against its current text; a credit counts only where the call adds it more often than it
/// removes it. The path is taken literally, resolved through every link, and compared ordinally to the
/// project root, so a write through a skill projection counts and a file whose real path leaves the
/// project is never read or judged. A Codex apply_patch, a shell command or any other write is not
/// judged here; the repository test over <c>skills/</c> catches what they add.
/// </summary>
public static partial class GuardCommand
{
    /// <summary>The warn's identity: its pass-through marker is keyed by it, the file and the credits.</summary>
    internal const string SkillCreditKey = "dydo:skill-credit-line";

    private const int SkillCreditExamples = 3;

    // A file larger than this is no skill text: it is not read, and the write is not judged.
    private const long SkillCreditMaxFileBytes = 8 << 20;

    private const int MaxLinkHops = 40;

    private static WarnStep? SkillCreditWarn(GuardContext ctx, GuardEnv env)
    {
        if (env.ProjectRoot == null || ctx.WrittenPath == null || ctx.WrittenText == null
            || RealPath(env.ProjectRoot) is not { } root
            || SkillFile(ctx.WrittenPath, ctx.Cwd ?? Environment.CurrentDirectory, root) is not { } file
            || ExistingText(file.Real) is not { } existing)
            return null;

        var after = ctx.ReplacedText is { Length: > 0 } replaced
            ? EditResult(existing, replaced, ctx.WrittenText, ctx.ReplaceAll)
            : ctx.WrittenText;
        var found = AddedCredits(after, existing).Distinct().ToList();
        if (found.Count == 0)
            return null;

        var examples = string.Join("\n", found.Take(SkillCreditExamples).Select(c => $"    {file.Relative}: {SkillCreditComments.Shown(c)}"));
        var more = found.Count > SkillCreditExamples ? $"\n    and {found.Count - SkillCreditExamples} more" : "";
        var nudge = new NudgeConfig
        {
            Pattern = SkillCreditKey,
            Severity = "warn",
            Message = "This write puts a credit comment into a skill. An agent reads every line of a skill it loads, so a skill "
                + "carries no credits: put each one in its upstream's file under third-party-notices/ (repository, "
                + "skill, commit, license) and leave it out of the skill.\n" + examples + more,
        };
        var marker = CommandWarnMarkerName(SkillCreditKey, file.Relative + "\0" + string.Join("\0", found));
        return new WarnStep(nudge, Match.Empty, marker, "Retry the same write to proceed anyway.");
    }

    // The file an Edit leaves: every occurrence replaced with replace_all; otherwise the one
    // occurrence, and the file unchanged when the old string is missing or ambiguous, as the host
    // then refuses the edit.
    private static string EditResult(string existing, string replaced, string written, bool replaceAll)
    {
        if (replaceAll)
            return existing.Replace(replaced, written, StringComparison.Ordinal);
        var first = existing.IndexOf(replaced, StringComparison.Ordinal);
        if (first < 0 || existing.IndexOf(replaced, first + replaced.Length, StringComparison.Ordinal) >= 0)
            return existing;
        return string.Concat(existing.AsSpan(0, first), written, existing.AsSpan(first + replaced.Length));
    }

    // The written file's real path and its project-relative form, when it lies under skills/.
    private static (string Real, string Relative)? SkillFile(string path, string cwd, string root)
    {
        if (RealPath(Path.Combine(cwd, path)) is not { } real)
            return null;
        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        if (!real.StartsWith(prefix, StringComparison.Ordinal))
            return null;
        var relative = real[prefix.Length..];
        if (Path.DirectorySeparatorChar == '\\')
            relative = relative.Replace('\\', '/');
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
            foreach (var part in full[current.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
            {
                var next = Path.Combine(current, part);
                FileSystemInfo info = Directory.Exists(next) ? new DirectoryInfo(next) : new FileInfo(next);
                if (info.LinkTarget != null)
                {
                    if (++hops > MaxLinkHops || info.ResolveLinkTarget(returnFinalTarget: true) is not { } target
                        || RealPath(target.FullName, hops) is not { } resolved)
                        return null;
                    next = resolved;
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
            return file.Length <= SkillCreditMaxFileBytes ? SkillCreditComments.Decode(File.ReadAllBytes(real)) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // The credits the text after holds more often than the text before.
    private static IEnumerable<string> AddedCredits(string after, string before)
    {
        var held = SkillCreditComments.Find(before).GroupBy(c => c.Credit).ToDictionary(g => g.Key, g => g.Count());
        return SkillCreditComments.Find(after).Select(c => c.Credit).GroupBy(c => c).SelectMany(g => g.Skip(held.GetValueOrDefault(g.Key)));
    }
}
