namespace DynaDocs.Commands;

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DynaDocs.Models;
using DynaDocs.Services;
using DynaDocs.Utils;

/// <summary>
/// The skill-credit nudge (DYD-1885). After a Claude Write, Edit or MultiEdit, or a Codex apply_patch,
/// has landed, the PostToolUse hook reads each written file that lies under the project's
/// <c>skills/</c> from disk and finds its credit comments with <see cref="SkillCreditComments"/>, the
/// matcher the repository test uses, so nothing about the write is predicted. A credit not shown
/// before for that file goes back to the agent once, as additionalContext. This lane never denies:
/// every path, a fault included, exits 0.
/// </summary>
public static partial class GuardCommand
{
    // DYD-1882: a larger file is not read; the repository test still scans every skill file.
    internal const long SkillCreditMaxFileBytes = 8 * 1024 * 1024;

    private static bool IsPostToolUseHook(GuardContext ctx) =>
        !ctx.HasCliArgs && ctx.HookEventName == "PostToolUse";

    private static int NudgeSkillCredits(GuardContext ctx)
    {
        try
        {
            var baseDir = ctx.Cwd ?? Environment.CurrentDirectory;
            var lines = ResolvePatchTargets(ctx.WriteTargets, ctx.Cwd)
                .Where(t => t.Kind != WriteTargetKind.Delete)
                .Select(t => LandedPath(Path.GetFullPath(t.Path, baseDir)))
                .Distinct()
                .SelectMany(UnshownSkillCredits)
                .ToList();
            if (lines.Count > 0)
                AddPostToolUseContext(
                    "NOTICE: A skill file carries a credit comment. Move each credit to its upstream's file under "
                    + "third-party-notices/ and delete it from the skill; a repository test fails CI on any credit left "
                    + "in a skill file:\n" + string.Join("\n", lines));
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"WARNING: dydo guard skipped the skill-credit check: {ex.Message}");
        }
        return ExitCodes.Success;
    }

    // The credits in a file under its project's skills/, each as "path:line: comment", that this
    // project has not shown for that file before; each is marked shown.
    private static IEnumerable<string> UnshownSkillCredits(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.Length > SkillCreditMaxFileBytes)
            return [];
        var config = new ConfigService();
        var root = config.GetProjectRoot(file.DirectoryName);
        if (root == null)
            return [];
        var relative = Path.GetRelativePath(root, path).Replace('\\', '/');
        if (!relative.StartsWith("skills/", StringComparison.Ordinal))
            return [];
        var text = SkillCreditComments.Decode(File.ReadAllBytes(path));
        if (text == null)
            return [];

        var markerDir = Path.Combine(config.GetDydoRoot(root), "_system", ".local");
        var unshown = new List<string>();
        foreach (var (line, credit) in SkillCreditComments.Find(text))
        {
            var marker = Path.Combine(markerDir, "skill-credit-" + Hash(relative + "\n" + credit));
            if (File.Exists(marker))
                continue;
            Directory.CreateDirectory(markerDir);
            File.WriteAllText(marker, DateTime.UtcNow.ToString("o"));
            unshown.Add($"{relative}:{line}: {SkillCreditComments.Shown(credit)}");
        }
        return unshown;
    }

    private static string Hash(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16].ToLowerInvariant();

    // The path with every link on it followed, so a write through a host's skill projection
    // (.claude/skills/<name>, a relative link into skills/) is judged where it landed. PrReady's
    // RealPath refuses a '..' target, which every projection link is.
    private static string LandedPath(string fullPath)
    {
        var root = Path.GetPathRoot(fullPath)!;
        var current = root;
        foreach (var part in fullPath[root.Length..].Split(Path.DirectorySeparatorChar, StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            FileSystemInfo info = Directory.Exists(current) ? new DirectoryInfo(current) : new FileInfo(current);
            if (info.ResolveLinkTarget(returnFinalTarget: true) is { } target)
                current = target.FullName;
        }
        return current;
    }

    /// <summary>
    /// Writes one PostToolUse object carrying <paramref name="context"/> to stdout, ASCII-escaped as the
    /// deny decision is, so a shell that re-encodes stdout cannot break it.
    /// </summary>
    private static void AddPostToolUseContext(string context)
    {
        using var buffer = new MemoryStream();
        using (var json = new Utf8JsonWriter(buffer))
        {
            json.WriteStartObject();
            json.WriteStartObject("hookSpecificOutput");
            json.WriteString("hookEventName", "PostToolUse");
            json.WriteString("additionalContext", context);
            json.WriteEndObject();
            json.WriteEndObject();
        }
        Console.Out.WriteLine(Encoding.UTF8.GetString(buffer.ToArray()));
    }
}
