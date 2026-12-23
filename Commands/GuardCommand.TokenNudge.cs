namespace DynaDocs.Commands;

using System.Collections.Concurrent;
using DynaDocs.Models;
using DynaDocs.Services;

/// <summary>
/// The edit-time token nudge (DYD-342, DR 069 rule 1). After a write lands a file past the token limit,
/// the post-write lane asks the agent whether the file is still one thing, rather than demanding a
/// split. A marker per file keeps the size at its last nudge, across sessions, and the nudge fires
/// again only once the file has grown <see cref="TokenRenudgeGrowth"/> tokens past it, so a file
/// hovering at the limit is not nudged on every edit. Agent scratch, git-ignored files and the limit's
/// ignore file are out of scope. Like the skill-comment nudge, it only adds context and never blocks.
/// </summary>
public static partial class GuardCommand
{
    internal const long TokenRenudgeGrowth = 1000;

    private const string TokenNotice =
        "NOTICE: A file you wrote is past the token limit (DR 069). Is it still one thing? Where are its seams? "
        + "Split it along them; if its paths are not your ticket's, report it instead. A cohesive file that must "
        + "stay whole is a call for your officer, and a file nobody writes by hand goes in the limit's ignore file "
        + "with a reason. The changed-file gate in dydo pr-ready fails it otherwise:";

    // Hands over a line for each landed file past the limit whose nudge this call claims.
    private static void ShowTokenNudges(GuardContext ctx, ConcurrentQueue<string> shown)
    {
        var baseDir = ctx.Cwd ?? Environment.CurrentDirectory;
        var landed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var target in ctx.WriteTargets.Where(t => t.Kind != WriteTargetKind.Delete).Select(t => t.Path))
        {
            try
            {
                var path = LandedPath(Path.GetFullPath(target, baseDir));
                if (landed.Add(path) && TokenNudge(path) is { } line)
                    shown.Enqueue(line);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"WARNING: dydo guard skipped the token-limit check of {target}: {ex.Message}");
            }
        }
    }

    private static string? TokenNudge(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists || file.LinkTarget != null)
            return null;
        var config = new ConfigService();
        var root = config.GetProjectRoot(file.DirectoryName);
        if (root == null)
            return null;
        var limit = TokenLimit.Load(root, config.LoadConfig(root));
        var relative = Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');
        var dydoRoot = config.GetDydoRoot(root);
        if (!limit.IsOver(file.Length) || IsAgentScratch(root, dydoRoot, relative) || limit.Ignores(relative)
            || GitRunner.Run(root, "check-ignore", "-q", "--", relative).Ok)
            return null;

        var tokens = TokenLimit.Count(file.Length);
        var marker = Path.Combine(dydoRoot, "_system", ".local", "token-limit-" + Hash(relative));
        if (File.Exists(marker) && long.TryParse(File.ReadAllText(marker).Trim(), out var nudged) && tokens < nudged + TokenRenudgeGrowth)
            return null;
        Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
        File.WriteAllText(marker, tokens.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return $"{relative}: {tokens} tokens, limit {limit.Tokens}";
    }

    private static bool IsAgentScratch(string root, string dydoRoot, string relative)
    {
        var agents = Path.GetRelativePath(root, Path.Combine(dydoRoot, "agents")).Replace(Path.DirectorySeparatorChar, '/') + "/";
        return relative.StartsWith(agents, StringComparison.Ordinal) || relative.StartsWith("artifacts/", StringComparison.Ordinal);
    }
}
