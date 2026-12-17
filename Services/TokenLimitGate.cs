namespace DynaDocs.Services;

using DynaDocs.Utils;

/// <summary>
/// The changed-file gate of DR 069 rule 1: every file the branch adds or changes against its merge
/// target, committed, uncommitted or untracked, stays within <see cref="TokenLimit"/>. A file the
/// change does not touch is not gated (DR 068 rule 5). <c>dydo pr-ready</c> runs it, so it holds at
/// every stage that opens a PR, the landing included.
/// </summary>
internal static class TokenLimitGate
{
    /// <summary>
    /// The gate's problems, which make the tree not ready, and its warnings, which do not: a merge
    /// target it cannot find is a warning, as the explained-code check's is.
    /// </summary>
    public static (List<string> Problems, List<string> Warnings) Check(string directory, string? baseRef)
    {
        var git = GitRunner.Run(directory, "rev-parse", "--show-toplevel");
        if (!git.Ok) return ([], []);
        var gitRoot = git.Text.Trim();
        var projectRoot = PathUtils.FindProjectRoot(directory) ?? gitRoot;
        var limit = TokenLimit.Load(projectRoot, new ConfigService().LoadConfig(directory));

        // A clone from a forge carries origin/HEAD; a repository without one, and no --base, has no
        // merge target to compare with, and stays quiet.
        var fork = GitRunner.Run(gitRoot, "merge-base", "HEAD", baseRef ?? "origin/HEAD");
        if (!fork.Ok)
            return (limit.Problems, baseRef == null ? []
                : [$"token-limit gate unavailable against '{baseRef}'; supply --base <merge-target>: {fork.Error}"]);

        var changed = GitRunner.Run(gitRoot, "diff", "--name-only", "--diff-filter=AMRC", "-z", fork.Text.Trim(), "--");
        var untracked = GitRunner.Run(gitRoot, "ls-files", "--others", "--exclude-standard", "-z");
        if (!changed.Ok || !untracked.Ok)
            return (limit.Problems, [$"token-limit gate unavailable: {changed.Error}{untracked.Error}"]);

        var problems = limit.Problems;
        foreach (var path in changed.Entries.Concat(untracked.Entries).Distinct().Order(StringComparer.Ordinal))
        {
            var file = new FileInfo(Path.Combine(gitRoot, path));
            if (!file.Exists || file.LinkTarget != null || !limit.IsOver(file.Length)) continue;
            var relative = PathUtils.NormalizePath(Path.GetRelativePath(projectRoot, file.FullName));
            if (limit.Ignores(relative)) continue;
            problems.Add($"{path} is {TokenLimit.Count(file.Length)} tokens (bytes ÷ 4), over the {limit.Tokens}-token limit; "
                + $"split it, or list a file nobody writes by hand in {limit.IgnoreFile} with a reason (DR 069)");
        }
        return (problems, []);
    }
}
