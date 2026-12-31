namespace DynaDocs.Commands;

using System.Text.RegularExpressions;
using DynaDocs.Services;

public static partial class GuardCommand
{
    private static readonly string[] DefaultBranchNames = ["master", "main"];

    internal static int? BlockIfMergeRoute(string command, IReadOnlyList<string>? argv, string? cwd, ShellDialect shell, GuardEnv env)
    {
        var directory = CallDirectory(cwd, env);
        var routes = argv != null
            ? PrCallScanner.FindMergeRoutesInArgv(argv, directory)
            : PrCallScanner.FindMergeRoutes(command, directory, shell);
        if (routes.FirstOrDefault(r => r.Kind == MergeRouteKind.Merge) is { } merge)
            return RefusePr("BLOCKED: Agents merge PRs only through dydo merge, never with gh or the GitHub API (DR 061).",
                $"  Detected: {merge.Form}",
                "  Only the user merges one-way or reserved PRs on any target.",
                "  Run dydo merge <pr> --match-head-commit <PR head sha40> --match-base-commit <base-tip sha40>",
                "  for a reviewed, unreserved two-way PR into feature/* or the default branch. Read the base's tip from the branch ref",
                "  (git ls-remote origin refs/heads/<base>), never from the PR's baseRefOid.",
                "  Into the default branch it lands only a two-way PR. A one-way PR, or one it cannot judge, waits for",
                "  the user's click; any other refusal says what to fix before a rerun.");
        if (routes.FirstOrDefault(r => r.Kind == MergeRouteKind.DefaultBranchChange) is { } change)
            return RefusePr("BLOCKED: Agents do not change the repository's default branch; the default branch is the user's (DR 061).",
                $"  Detected: {change.Form}",
                "  Use dydo merge for a reviewed, unreserved two-way PR into feature/*.");

        if (routes.Count > 0 && NoGitAnswer(directory) is { } silent)
            return RefusePr("BLOCKED: The guard cannot tell whether this git push updates the default branch, which is the user's (DR 061).",
                $"  Detected: {routes[0].Form}", silent);
        foreach (var push in routes)
        {
            var tree = Path.GetFullPath(Path.Combine(directory, push.Directory ?? ""));
            if (PushedBranch(push.Destination!, tree) is { } branch && DefaultBranchMatch(branch, tree) is { } target)
                return RefusePr($"BLOCKED: This git push updates {target}, the default branch, and the default branch is the user's (DR 061).",
                    $"  Detected: {push.Form}",
                    "  Push your own branch and open a PR. Use dydo merge only for a reviewed, unreserved two-way PR.");
        }
        return null;
    }

    private static string? NoGitAnswer(string directory)
    {
        var git = GitRunner.Run(directory, "version");
        if (git.Ok)
            return null;
        return git.Started
            ? $"  {git.Error}. Make the call from a folder where git runs."
            : $"  {git.Error}. Put git on the PATH of the program that runs the guard, then retry.";
    }

    private static string CallDirectory(string? cwd, GuardEnv env) =>
        Path.GetFullPath(cwd ?? env.ProjectRoot ?? Environment.CurrentDirectory);

    private static string? PushedBranch(string destination, string tree)
    {
        if (destination is not (MergeRoute.CurrentBranch or MergeRoute.Upstream))
            return destination;
        var current = GitText(tree, "symbolic-ref", "--quiet", "--short", "HEAD");
        if (current == null || destination == MergeRoute.CurrentBranch)
            return current;
        var upstream = GitText(tree, "config", "--get", $"branch.{current}.merge");
        return upstream?.StartsWith("refs/heads/", StringComparison.Ordinal) == true ? upstream["refs/heads/".Length..] : current;
    }

    private static string? DefaultBranchMatch(string branch, string tree)
    {
        var originHead = GitText(tree, "symbolic-ref", "--quiet", "--short", "refs/remotes/origin/HEAD");
        var names = originHead?.StartsWith("origin/", StringComparison.Ordinal) == true
            ? [.. DefaultBranchNames, originHead["origin/".Length..]]
            : DefaultBranchNames;
        var glob = new Regex($"^{Regex.Escape(branch).Replace(@"\*", ".*")}$", RegexOptions.IgnoreCase);
        return names.FirstOrDefault(glob.IsMatch);
    }

    private static string? GitText(string tree, params string[] args)
    {
        var result = GitRunner.Run(tree, args);
        var text = result.Text.Trim();
        return result.Ok && text.Length > 0 ? text : null;
    }
}
