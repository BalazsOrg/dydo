namespace DynaDocs.Commands;

using DynaDocs.Utils;

public static partial class GuardCommand
{
    internal static int? CheckNewFileNudges(IReadOnlyList<string> targets, string? cwd, GuardEnv env)
    {
        var nudges = env.Config?.Nudges.Where(n => n.IsNewFileMatch).ToList() ?? [];
        if (nudges.Count == 0 || env.ProjectRoot == null) return null;

        var warns = new List<WarnStep>();
        var newPaths = NewProjectPaths(targets, cwd ?? Environment.CurrentDirectory, env.ProjectRoot);
        return MatchNewFileNudges(nudges, newPaths, warns) ?? EnforceWarns(warns, env);
    }

    private static int? MatchNewFileNudges(List<Models.NudgeConfig> nudges, List<string> newPaths, List<WarnStep> warns)
    {
        foreach (var nudge in nudges)
        {
            var regex = CompiledNudge(nudge.Pattern);
            var match = regex == null ? null : newPaths.Select(p => regex.Match(p)).FirstOrDefault(m => m.Success);
            if (match == null) continue;

            if (IsWarn(nudge))
            {
                warns.Add(new WarnStep(nudge, match, $".nudge-new-file-{ComputeNudgeHash(nudge.Pattern)}",
                    "Retry the same write to proceed anyway."));
                continue;
            }

            var verdict = EnforceNudge(nudge, match);
            if (verdict != null) return verdict;
        }

        return null;
    }

    private static List<string> NewProjectPaths(IEnumerable<string> targets, string cwd, string projectRoot)
    {
        var paths = new List<string>();
        foreach (var target in targets)
        {
            var absolute = PathUtils.CollapseRelativeSegments(Path.Combine(cwd, target));
            if (File.Exists(absolute) || Directory.Exists(absolute))
                continue;

            var relative = ProjectRelativePath(absolute, projectRoot);
            if (relative != null)
                paths.Add(relative);
        }

        return paths;
    }

    internal static string? ProjectRelativePath(string absolute, string projectRoot)
    {
        var relative = Path.GetRelativePath(projectRoot, absolute).Replace('\\', '/');
        var outside = Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith("../", StringComparison.Ordinal);
        return outside ? null : relative;
    }
}
