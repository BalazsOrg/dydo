namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Utils;

/// <summary>
/// The skill-credit nudge (DYD-1852): credits for borrowed material live in <c>third-party-notices/</c>,
/// never in a skill. A write tool call that adds a credit comment (<see cref="SkillCreditComments"/>)
/// to a file under the project's <c>skills/</c> meets a warn, together with the call's new-file
/// nudges: it blocks once and the same write, retried, passes. Each file is judged on the text the
/// call leaves: Write's content, the file an Edit leaves (its old string replaced), or a Codex
/// apply_patch section applied to the current file (an Add File's lines, an Update File's hunks, a
/// Move to's destination), each against the destination's current text; a credit counts only where
/// the call adds it more often than it removes it. A patch that does not apply here is not judged.
/// The path is resolved through every link first and compared ordinally, so a write through a skill
/// projection counts and a file whose real path leaves the project is never read or judged. A credit
/// a shell command writes is not seen here; the repository test over <c>skills/</c> catches it.
/// </summary>
public static partial class GuardCommand
{
    /// <summary>The warn's identity: its pass-through marker is keyed by it, the files and the credits.</summary>
    internal const string SkillCreditKey = "dydo:skill-credit-line";

    private const int SkillCreditExamples = 3;

    // A file larger than this is no skill text: it is not read, and the write is not judged.
    private const long SkillCreditMaxFileBytes = 8 << 20;

    private const int MaxLinkHops = 40;

    private static readonly StringComparison PathComparison =
        OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    private static WarnStep? SkillCreditWarn(GuardContext ctx, GuardEnv env)
    {
        if (env.ProjectRoot == null || !IsMutatingCall(ctx.Action, ctx.ToolName) || RealPath(env.ProjectRoot) is not { } root)
            return null;

        var cwd = ctx.Cwd ?? Environment.CurrentDirectory;
        var found = new List<(string Path, string Credit)>();
        foreach (var write in WrittenFiles(ctx))
        {
            if (SkillFile(write.Path, cwd, root) is not { } file || ExistingText(file.Real) is not { } existing)
                continue;
            var source = write.Source == null ? existing : SkillSource(write.Source, cwd, root);
            if (source == null || write.After(source) is not { } after)
                continue;
            found.AddRange(AddedCredits(after, existing).Select(credit => (file.Relative, credit)));
        }
        found = [.. found.Distinct()];
        if (found.Count == 0)
            return null;

        var examples = string.Join("\n", found.Take(SkillCreditExamples).Select(f => $"    {f.Path}: {SkillCreditComments.Shown(f.Credit)}"));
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

    /// <summary>
    /// One file a call writes. <see cref="After"/> gives its text after the call from the text it starts
    /// from: the destination's own, or <see cref="Source"/>'s for a patch's move; null when it cannot be told.
    /// </summary>
    private sealed record WrittenFile(string Path, Func<string, string?> After, string? Source = null);

    private static IEnumerable<WrittenFile> WrittenFiles(GuardContext ctx)
    {
        if (ctx.ToolName == "apply_patch")
            return PatchedFiles(ctx.BashCommand ?? "");
        if (ctx.FilePath == null || ctx.WrittenText == null)
            return [];
        var written = ctx.WrittenText;
        if (ctx.ReplacedText is not { Length: > 0 } replaced)
            return [new WrittenFile(ctx.FilePath, _ => written)];
        // An Edit: the file with its old string replaced; one that does not hold it is left unchanged.
        return [new WrittenFile(ctx.FilePath, existing => existing.Replace(replaced, written, StringComparison.Ordinal))];
    }

    // A Codex patch's sections: an Add File's lines are the file; an Update File's hunks apply to the
    // file it names, landing at its Move to when it has one.
    private static List<WrittenFile> PatchedFiles(string patch)
    {
        var sections = new List<(string Path, string? MovedFrom, bool Add, List<string> Lines)>();
        foreach (var raw in patch.Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (PatchHeaderRegex().Match(line) is { Success: true } header)
            {
                var path = header.Groups[2].Value.Trim();
                if (header.Groups[1].Value == "Move to" && sections.Count > 0)
                    sections[^1] = sections[^1] with { Path = path, MovedFrom = sections[^1].Path };
                else
                    sections.Add((path, null, header.Groups[1].Value == "Add File", header.Groups[1].Value == "Delete File" ? null! : []));
            }
            else if (sections.Count > 0 && sections[^1].Lines != null && !line.StartsWith("*** ", StringComparison.Ordinal))
                sections[^1].Lines.Add(line);
        }
        return [.. sections.Where(s => s.Lines != null).Select(s => s.Add
            ? new WrittenFile(s.Path, _ => string.Join("\n", s.Lines.Where(l => l.StartsWith('+')).Select(l => l[1..])))
            : new WrittenFile(s.Path, start => ApplyHunks(start, s.Lines), s.MovedFrom))];
    }

    // An Update File section's hunks applied in order: each hunk's context and '-' lines are found from
    // where the last one ended and replaced by its context and '+' lines. Null when one is not found.
    private static string? ApplyHunks(string text, List<string> section)
    {
        var lines = text.Split('\n').ToList();
        var at = 0;
        foreach (var hunk in Hunks(section))
        {
            var before = hunk.Where(l => l.Length == 0 || l[0] is ' ' or '-').Select(l => l.Length == 0 ? "" : l[1..]).ToList();
            var after = hunk.Where(l => l.Length == 0 || l[0] is ' ' or '+').Select(l => l.Length == 0 ? "" : l[1..]).ToList();
            var found = Find(lines, before, at);
            if (found < 0)
                return null;
            lines.RemoveRange(found, before.Count);
            lines.InsertRange(found, after);
            at = found + after.Count;
        }
        return string.Join("\n", lines);
    }

    // A section's hunks, split at "@@" lines. A bare empty line inside a hunk is an empty context
    // line; trailing ones (the patch's own line ends) belong to no hunk.
    private static IEnumerable<List<string>> Hunks(List<string> section)
    {
        var hunk = new List<string>();
        foreach (var line in section)
        {
            if (line.StartsWith("@@", StringComparison.Ordinal))
            {
                if (Trimmed(hunk) is { Count: > 0 } done)
                    yield return done;
                hunk = [];
            }
            else if (line.Length == 0 || line[0] is ' ' or '+' or '-')
                hunk.Add(line);
        }
        if (Trimmed(hunk) is { Count: > 0 } last)
            yield return last;
    }

    private static List<string> Trimmed(List<string> hunk)
    {
        var end = hunk.Count;
        while (end > 0 && hunk[end - 1].Length == 0)
            end--;
        return hunk[..end];
    }

    // The first index at or after start where every line matches, ignoring trailing whitespace; -1 when none.
    private static int Find(List<string> lines, List<string> chunk, int start)
    {
        if (chunk.Count == 0)
            return Math.Min(start, lines.Count);
        for (var i = start; i + chunk.Count <= lines.Count; i++)
        {
            if (chunk.Select((c, k) => lines[i + k].TrimEnd() == c.TrimEnd()).All(x => x))
                return i;
        }
        return -1;
    }

    // A moved file's current text, when its real path lies inside the project.
    private static string? SkillSource(string path, string cwd, string root) =>
        InsideProject(path, cwd, root) is { } file ? ExistingText(file.Real) : null;

    // The written file's real path and its project-relative form, when it lies under skills/.
    private static (string Real, string Relative)? SkillFile(string path, string cwd, string root) =>
        InsideProject(path, cwd, root) is { } file && file.Relative.StartsWith("skills/", StringComparison.Ordinal) ? file : null;

    private static (string Real, string Relative)? InsideProject(string path, string cwd, string root)
    {
        var full = PathUtils.CollapseRelativeSegments(Path.Combine(cwd, path));
        if (RealPath(full) is not { } real)
            return null;
        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        return real.StartsWith(prefix, PathComparison) ? (real, real[prefix.Length..].Replace('\\', '/')) : null;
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

    [GeneratedRegex(@"^\*\*\* (Add File|Update File|Delete File|Move to): (.+)$")]
    private static partial Regex PatchHeaderRegex();
}
