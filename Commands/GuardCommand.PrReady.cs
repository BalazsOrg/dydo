namespace DynaDocs.Commands;

using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using DynaDocs.Services;
using DynaDocs.Utils;

public static partial class GuardCommand
{
    private static readonly StringComparer TreePaths = TreePathComparer();

    internal static int? CheckPrReady(string command, IReadOnlyList<string>? argv, string? cwd, ShellDialect shell, GuardEnv env)
    {
        var inheritedRepo = Environment.GetEnvironmentVariable("GH_REPO");
        var calls = argv != null ? PrCallScanner.FindInArgv(argv, inheritedRepo) : PrCallScanner.Find(command, shell, inheritedRepo);
        if (calls.Count == 0)
            return null;

        var directory = CallDirectory(cwd, env);
        if (NoGitAnswer(directory) is { } silent)
            return RefusePr("BLOCKED: The guard cannot check the tree this PR call shows.", silent);
        var directoryProblems = PrReadyCheck.TreeProblems(directory);
        if (directoryProblems == null)
            return null;

        if (calls.FirstOrDefault(c => c.Wrapper != null) is { } wrapped)
            return RefusePr($"BLOCKED: This command runs a PR call through {wrapped.Wrapper}, which the PR check does not read.",
                "  Wrapped PR calls are refused unread: run gh directly so the PR check can see it.");

        var originUrl = GitRunner.Run(directory, "remote", "get-url", "origin").Text;
        var origin = RepositoryId(originUrl);
        List<PrCall> own = [];
        List<string> elsewhere = [];
        foreach (var call in calls)
        {
            if (ForeignRepository(call, originUrl) is not { } foreign)
            {
                own.Add(call with { Directory = null });
                continue;
            }
            var (problems, mismatch) = NamedCheckout(call);
            if (problems == null)
                return RefusePr([$"BLOCKED: This PR names another repository, {foreign}; {directory} is a checkout of {origin ?? "no origin"}.",
                    .. mismatch == null ? (string[])[] : [$"  {call.Directory} {mismatch}."],
                    $"  Run it in that repo's checkout: start the command with env -C and the full path of a checkout whose origin is {foreign}, as in env -C /full/path/to/checkout gh ..."]);
            elsewhere.AddRange(TreeLines([call], call.Directory!, problems, hostSentNoCwd: false));
        }

        List<string> lines = [.. TreeLines([.. own.Distinct()], directory, directoryProblems, cwd == null), .. elsewhere.Distinct()];
        if (lines.Count == 0)
            return null;

        if (calls.Any(c => c.Branch == null))
            lines.Add("  If another worktree holds the PR's branch, name the branch in this same command to check that one instead: gh pr ready BRANCH, or gh pr create --head BRANCH, with the rest as it was.");
        var headline = lines.Exists(line => line.TrimStart().StartsWith(PrReadyCheck.ChangelogProblem, StringComparison.Ordinal))
            ? "BLOCKED: The changelog contains files that cannot go in this PR."
            : "BLOCKED: This PR would not match the branch in your tree.";
        return RefusePr([headline, .. lines, "  Run dydo pr-ready there and fix what it reports."]);
    }

    private static StringComparer TreePathComparer() =>
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static string? ForeignRepository(PrCall call, string originUrl) =>
        call.Repo != null && PrCallScanner.InRepository(call.Repo, originUrl) is var named
            && (RepositoryId(named) is not { } id || id != RepositoryId(originUrl))
            ? named
            : null;

    private static (List<string>? Problems, string? Mismatch) NamedCheckout(PrCall call)
    {
        if (call.Directory is not { } directory)
            return (null, null);
        if (!Path.IsPathFullyQualified(directory))
            return (null, "is not a full path, such as /home/me/repo or C:/repo");
        if (!Directory.Exists(directory))
            return (null, "is not a folder the guard can find");
        var originUrl = GitRunner.Run(directory, "remote", "get-url", "origin").Text;
        if (ForeignRepository(call, originUrl) != null)
            return (null, RepositoryId(originUrl) is { } other ? $"is a checkout of {other}" : "is a folder where git reads no origin that names a repository");
        return PrReadyCheck.TreeProblems(directory) is { } problems ? (problems, null) : (null, "is not a git work tree");
    }

    private static List<string> TreeLines(List<PrCall> calls, string directory, List<string> directoryProblems, bool hostSentNoCwd)
    {
        List<string> lines = [];
        List<(string Path, string? Branch)> trees = [];
        var worktrees = calls.Any(c => c.Branch != null)
            ? WorktreeEntry.Parse(GitRunner.Run(directory, "worktree", "list", "--porcelain").Text)
            : [];
        foreach (var call in calls)
        {
            if (call.Branch == null)
            {
                trees.Add((directory, null));
                continue;
            }
            var holders = worktrees.Where(w => w.Branch == call.Branch).Select(w => (w.Path, (string?)call.Branch)).ToList();
            if (holders.Count == 0)
                lines.Add($"  {call.BranchForm} names branch {call.Branch}, which no worktree of the repository in {directory} has checked out; check it out in a worktree and push it, then retry");
            trees.AddRange(holders);
        }

        var refused = lines.Count > 0;
        foreach (var (tree, branch) in trees.DistinctBy(t => t.Path, TreePaths))
        {
            var isDirectory = TreePaths.Equals(tree, directory);
            var problems = isDirectory ? directoryProblems : PrReadyCheck.TreeProblems(tree);
            if (problems == null)
            {
                lines.Add($"  {tree} holds branch {branch} but is not an available work tree; run git worktree prune in {directory}, or check the branch out again, then retry");
                refused = true;
                continue;
            }
            refused |= problems.Count > 0;
            lines.AddRange(problems.Select(p => $"  {p}"));
            lines.Add(CheckedLine(tree, problems.Count == 0, isDirectory && hostSentNoCwd));
        }
        return refused ? lines : [];
    }

    private static string CheckedLine(string tree, bool clean, bool projectRootFallback)
    {
        List<string> notes = [];
        if (projectRootFallback)
            notes.Add("the project root; the host sent no cwd");
        if (clean)
            notes.Add("clean, HEAD matches its upstream");
        return notes.Count == 0 ? $"  Checked: {tree}" : $"  Checked: {tree} ({string.Join("; ", notes)})";
    }

    private static int RefusePr(params string[] lines)
    {
        foreach (var line in lines)
            Console.Error.WriteLine(line);
        return ExitCodes.ToolError;
    }

    private static string? RepositoryId(string value)
    {
        var name = value.Trim().TrimEnd('/');
        if (name.EndsWith(".git", StringComparison.OrdinalIgnoreCase))
            name = name[..^4];

        string? host = null;
        if (RemoteUrlRegex().Match(name) is { Success: true } remote)
            (host, name) = (remote.Groups["host"].Value, remote.Groups["path"].Value);
        var parts = name.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (host == null && parts.Length == 3)
            (host, parts) = (parts[0], parts[1..]);
        if (parts.Length < 2 || (host == null && parts.Length != 2))
            return null;
        return $"{host ?? "github.com"}/{parts[^2]}/{parts[^1]}".ToLowerInvariant();
    }

    [GeneratedRegex(@"^(?:[a-z][a-z0-9+.-]*://(?:[^@/]*@)?(?<host>[^/:]+)(?::\d+)?/|(?:[^@/:]+@)?(?<host>[^/:]+):(?!/))(?<path>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex RemoteUrlRegex();

    internal const int PrBodyFileMaxBytes = 256 * 1024;

    private const int MaxPathLinks = 40;

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static readonly char[] PathSeparators = [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar];

    private static readonly Dictionary<string, string> NoGitEnvironment = [];

    private static string? PrBodyAt(string command, int launch, string? cwd, ShellDialect shell, GuardEnv env,
        IOffLimitsService offLimitsService) =>
        PrCallScanner.BodyFileAt(command, launch, shell) is { } file
            ? ReadPrBodyFile(file, CallDirectory(cwd, env), offLimitsService)
            : null;

    internal static string? ReadPrBodyFile(string path, string directory, IOffLimitsService offLimits)
    {
        if (path == "-" || Names(path) == null)
            return null;
        try
        {
            var named = Path.GetFullPath(path, directory);
            if (RealPath(named) is not { } file
                || !InWorkTreeOf(file, directory)
                || offLimits.IsPathOffLimits(named) != null || offLimits.IsPathOffLimits(file) != null)
                return null;
            return BoundedText(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException
                                       or NotSupportedException or SecurityException)
        {
            return null;
        }
    }

    private static bool InWorkTreeOf(string file, string directory)
    {
        var tree = WorkTreeOf(directory);
        return tree != null && Path.GetDirectoryName(file) is { } parent && Directory.Exists(parent)
            && WorkTreeOf(parent) == tree;
    }

    // QUIRK(Git): an inherited GIT_DIR or GIT_WORK_TREE overrules the folder that git is started in.
    private static string? WorkTreeOf(string directory)
    {
        var top = GitRunner.RunIsolated(directory, NoGitEnvironment, "rev-parse", "--is-inside-work-tree", "--show-toplevel");
        return top.Ok && top.Text.Split('\n', 2, StringSplitOptions.TrimEntries) is ["true", var root]
            ? Path.GetFullPath(root)
            : null;
    }

    private static string? BoundedText(string file)
    {
        var info = new FileInfo(file);
        if (!info.Exists || info.Length == 0)
            return null;

        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var buffer = new byte[PrBodyFileMaxBytes + 1];
        var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        return read > PrBodyFileMaxBytes ? null : StrictUtf8.GetString(buffer, 0, read);
    }

    private static string? RealPath(string path)
    {
        var resolved = Path.GetPathRoot(path)!;
        var pending = new Stack<string>(path[resolved.Length..].Split(PathSeparators).Reverse());
        var links = 0;
        while (pending.TryPop(out var name))
        {
            var next = Path.Join(resolved, name);
            if (new FileInfo(next).LinkTarget is not { } target)
            {
                resolved = next;
                continue;
            }
            if (++links > MaxPathLinks || Names(target) is not { } names)
                return null;

            var targetRoot = Path.GetPathRoot(target)!;
            if (targetRoot.Length > 0)
                resolved = targetRoot;
            foreach (var part in names.Reverse())
                pending.Push(part);
        }
        return resolved;
    }

    private static string[]? Names(string path)
    {
        var names = path[(Path.GetPathRoot(path)?.Length ?? 0)..].Split(PathSeparators);
        return names.Any(name => name is "" or "." or "..") ? null : names;
    }
}
