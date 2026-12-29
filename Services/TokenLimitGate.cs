namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

/// <summary>
/// The token-limit rule of DR 069. Against a merge target it gates every file the branch adds or
/// changes, type changes included, committed, uncommitted or untracked; a file the change does not
/// touch is not gated (DR 068 rule 5), nor is one a project holds as dydo ships it. A target that is missing, invalid or shares no history is a
/// failure with guidance, never a silent pass. The whole-tree run only reports. <c>dydo pr-ready</c>
/// and <c>dydo token-limit</c>, which the static gate runs, share it.
/// </summary>
internal static class TokenLimitGate
{
    private const string DefaultBase = "origin/HEAD";

    public static TokenLimitReport Changed(string directory, string? baseRef)
    {
        var (gitRoot, limit) = Load(directory);
        var target = baseRef ?? DefaultBase;
        var error = BaseError(gitRoot, baseRef, target, out var fork);
        if (error != null)
            return new("changed", target, limit, [], error);

        var changed = GitRunner.Run(gitRoot, "diff", "--name-only", "--diff-filter=AMRCT", "-z", fork, "--");
        var untracked = GitRunner.Run(gitRoot, "ls-files", "--others", "--exclude-standard", "-z");
        if (!changed.Ok || !untracked.Ok)
            return new("changed", target, limit, [],
                $"token-limit gate cannot list the files changed since '{target}': {changed.Error}{untracked.Error}");
        return new("changed", target, limit, OverLimit(gitRoot, limit, changed.Entries.Concat(untracked.Entries)), null);
    }

    public static TokenLimitReport WholeTree(string directory)
    {
        var (gitRoot, limit) = Load(directory);
        var files = GitRunner.Run(gitRoot, "ls-files", "--cached", "--others", "--exclude-standard", "-z");
        if (!files.Ok)
            return new("tree", null, limit, [], null, ListingError: files.Error);
        return new("tree", null, limit, OverLimit(gitRoot, limit, files.Entries), null);
    }

    private static (string GitRoot, TokenLimit Limit) Load(string directory)
    {
        var git = GitRunner.Run(directory, "rev-parse", "--show-toplevel");
        if (!git.Ok)
            throw new InvalidOperationException(git.Started ? $"{directory} is not inside a git work tree" : git.Unchecked);
        var gitRoot = git.Text.Trim();
        List<string> passedOver = [];
        var (projectRoot, config) = NearestConfig(directory, passedOver);
        var limit = TokenLimit.Load(projectRoot ?? gitRoot, config);
        limit.Warnings.AddRange(passedOver);
        return (gitRoot, limit);
    }

    private static (string? ProjectRoot, DydoConfig? Config) NearestConfig(string directory, List<string> passedOver)
    {
        for (var folder = new DirectoryInfo(directory); folder != null; folder = folder.Parent)
        {
            var path = Path.Combine(folder.FullName, ConfigService.ConfigFileName);
            if (!File.Exists(path))
                continue;
            try
            {
                return (folder.FullName, ConfigService.ReadFile(path));
            }
            catch (Exception ex) when (ex is InvalidDataException or IOException or UnauthorizedAccessException)
            {
                if (ConfigService.SameRepository(folder.FullName, directory))
                    throw;
                passedOver.Add($"the token limit ignores {path}, which is outside this repository and cannot be read: {ex.Message}");
            }
        }
        return (null, null);
    }

    private static string? BaseError(string gitRoot, string? baseRef, string target, out string fork)
    {
        fork = "";
        if (!GitRunner.Run(gitRoot, "rev-parse", "--verify", "--quiet", target + "^{commit}").Ok)
            return baseRef == null
                ? $"token-limit gate has no merge target: {DefaultBase} does not resolve; pass --base <the PR's target branch>, such as --base origin/feature/<project>"
                : $"token-limit gate base '{baseRef}' does not resolve to a commit; pass --base <the PR's target branch> as the local remote-tracking ref, after git fetch";
        var mergeBase = GitRunner.Run(gitRoot, "merge-base", "HEAD", target);
        if (!mergeBase.Ok)
            return $"token-limit gate cannot compare with '{target}': no merge base with HEAD; pass --base <the branch this one was cut from>";
        fork = mergeBase.Text.Trim();
        return null;
    }

    private static List<OverLimitFile> OverLimit(string gitRoot, TokenLimit limit, IEnumerable<string> paths)
    {
        List<OverLimitFile> over = [];
        foreach (var path in paths.Distinct().Order(StringComparer.Ordinal))
        {
            var file = new FileInfo(Path.Combine(gitRoot, path));
            if (!file.Exists || file.LinkTarget != null || !limit.IsOver(file.Length)) continue;
            var relative = PathUtils.NormalizePath(Path.GetRelativePath(limit.ProjectRoot, file.FullName));
            if (!limit.Ignores(relative) && !ShippedFiles.HoldsUnchanged(limit.ProjectRoot, relative))
                over.Add(new(path, TokenLimit.Count(file.Length)));
        }
        return over;
    }
}
