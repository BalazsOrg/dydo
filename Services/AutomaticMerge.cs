namespace DynaDocs.Services;

/// <summary>
/// git's automatic merge of two commits, <c>git merge-tree --write-tree</c>: the tree it gives, or that it
/// conflicts. It runs in a scratch bare repository that borrows the real object store, without the
/// repository's config or attributes or any inherited <c>GIT_*</c> variable, so no merge driver, builtin or
/// configured, decides and no object is written into the repository.
/// </summary>
/// <param name="Tree">The merged tree; null when the merge conflicts or git failed.</param>
/// <param name="Conflicts">The paths that conflict; empty when the merge is clean or git failed.</param>
/// <param name="Error">Why git could not tell, such as a git without <c>merge-tree --write-tree</c>; null when it could.</param>
internal sealed record AutomaticMerge(string? Tree, IReadOnlyList<string> Conflicts, string? Error)
{
    private static readonly Dictionary<string, string> NoEnvironment = [];

    /// <param name="first">The first parent, a full commit hash.</param>
    /// <param name="second">The second parent, a full commit hash.</param>
    public static AutomaticMerge Of(string repository, string first, string second) =>
        InScratch(repository, git => Read(git([.. MergeTree, first, second])), Failed);

    /// <summary>
    /// The files whose change by an earlier merge neither the target nor its automatic merge with the head holds: making the
    /// change again would change them. A file where making it again conflicts was reworked since, and is not one of them.
    /// </summary>
    /// <param name="landing">The earlier merge and its first parent, full commit hashes.</param>
    /// <returns>The files, and why git could not tell; none when the target and the head conflict.</returns>
    public static (IReadOnlyList<string> Files, string? Error) LeftOut(string repository, (string Parent, string Merge) landing, string target, string head) =>
        InScratch<(IReadOnlyList<string> Files, string? Error)>(repository, git =>
        {
            var merged = Read(git([.. MergeTree, target, head]));
            if (merged.Tree == null)
                return ([], merged.Error);
            var combined = git(["commit-tree", "-p", target, "-m", "combined", merged.Tree]);
            if (!combined.Ok)
                return ([], Reason(combined));
            var before = MadeAgain(git, landing, target);
            var after = MadeAgain(git, landing, combined.Text.Trim());
            return ([.. before.Files.Intersect(after.Files)], before.Error ?? after.Error);
        }, error => ([], error));

    private static readonly string[] MergeTree = ["merge-tree", "--write-tree", "--no-messages", "--name-only"];

    // The files that making the landing's change again on the commit would change, without those where it conflicts.
    private static (IReadOnlyList<string> Files, string? Error) MadeAgain(Func<string[], GitResult> git, (string Parent, string Merge) landing, string commit)
    {
        var again = git([.. MergeTree, $"--merge-base={landing.Parent}", commit, landing.Merge]);
        if (again.ExitCode is not (0 or 1) || Lines(again) is not [var tree, .. var conflicts])
            return ([], Reason(again));
        var changed = git(["diff-tree", "-r", "--no-renames", "--name-only", commit + "^{tree}", tree]);
        return changed.Ok ? ([.. Lines(changed).Except(conflicts)], null) : ([], Reason(changed));
    }

    private static T InScratch<T>(string repository, Func<Func<string[], GitResult>, T> ask, Func<string, T> failed)
    {
        var store = GitRunner.RunIsolated(repository, NoEnvironment, "rev-parse", "--path-format=absolute", "--git-path", "objects");
        // The scratch repository can read the borrowed objects only in their own format, SHA-1 or SHA-256.
        var format = GitRunner.RunIsolated(repository, NoEnvironment, "rev-parse", "--show-object-format");
        if (new[] { store, format }.FirstOrDefault(result => !result.Ok) is { } unread)
            return failed(unread.Error);

        var scratch = Path.Combine(Path.GetTempPath(), "dydo-merge-tree-" + Guid.NewGuid().ToString("N"));
        try
        {
            var (init, git) = Isolated(scratch, store.Text.Trim(), format.Text.Trim());
            return init.Ok ? ask(git) : failed(Reason(init));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return failed($"its scratch repository {scratch} failed: {ex.Message}");
        }
        finally
        {
            DeleteScratch(scratch);
        }
    }

    private static AutomaticMerge Failed(string error) => new(null, [], error);

    // The tree comes first; a conflicted merge, exit 1, names each conflicting path after it.
    private static AutomaticMerge Read(GitResult merge) => (merge.ExitCode, Lines(merge)) switch
    {
        (0, [var tree]) => new AutomaticMerge(tree, [], null),
        (1, [_, .. var conflicts]) => new AutomaticMerge(null, conflicts, null),
        _ => Failed(Reason(merge))
    };

    private static string[] Lines(GitResult result) => result.Text.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);

    private static string Reason(GitResult result) => string.IsNullOrEmpty(result.Error) ? $"git exited {result.ExitCode}" : result.Error;

    // git merge-tree in a scratch bare repository that borrows the real object store as an alternate, so
    // the objects it writes go with the scratch directory, and no config or attributes but its own reach it:
    // a merge driver, even a builtin one such as union that needs no config, cannot resolve the changes away.
    // The scratch repository takes the real one's object format, or a SHA-1 scratch could not read SHA-256 objects.
    // Every source git consults, and how it is shut:
    // - environment: every inherited GIT_* is dropped (GIT_CONFIG_PARAMETERS and GIT_CONFIG_COUNT command-line
    //   config, GIT_CONFIG, GIT_CONFIG_SYSTEM, GIT_ATTR_SOURCE, GIT_TEMPLATE_DIR, GIT_DIR and the like); no -c is passed.
    // - system config ($(prefix)/etc/gitconfig, and Git for Windows' ProgramData config): GIT_CONFIG_NOSYSTEM=1.
    // - system attributes ($(prefix)/etc/gitattributes): GIT_ATTR_NOSYSTEM=1.
    // - global config (~/.gitconfig, $XDG_CONFIG_HOME/git/config): GIT_CONFIG_GLOBAL names an empty file in scratch.
    // - core.attributesFile: no config read sets it, and its default $XDG_CONFIG_HOME/git/attributes is in scratch,
    //   where no git directory exists.
    // - local config: only what git init writes into the scratch repository; worktree config is never read, as
    //   extensions.worktreeConfig is unset; includes come only from config files, and every one read is empty or init's.
    // - templates: --template= copies none, so no hooks, info/exclude or info/attributes land in $GIT_DIR/info.
    // - in-tree .gitattributes: the repository is bare with an unborn HEAD and no index, and attr.tree is unset,
    //   so no tree, index or worktree supplies attributes.
    private static (GitResult Init, Func<string[], GitResult> Git) Isolated(string scratch, string store, string objectFormat)
    {
        var bare = Path.Combine(scratch, "repo.git");
        Directory.CreateDirectory(scratch);
        var isolated = ScratchEnvironment(scratch);
        File.WriteAllText(isolated["GIT_CONFIG_GLOBAL"], "");
        var init = GitRunner.RunIsolated(scratch, isolated, "init", "--bare", "--quiet", "--template=",
            $"--object-format={objectFormat}", bare);
        if (!init.Ok)
            return (init, _ => init);
        // One path per line; quoted, a path holding a quote, a backslash or a newline survives intact.
        File.WriteAllText(Path.Combine(bare, "objects", "info", "alternates"), CQuoted(store) + "\n");
        isolated["GIT_DIR"] = bare;
        return (init, arguments => GitRunner.RunIsolated(bare, isolated, arguments));
    }

    /// <summary>The variables the scratch git runs with, on top of an environment stripped of every <c>GIT_*</c>.</summary>
    private static Dictionary<string, string> ScratchEnvironment(string scratch) => new()
    {
        ["GIT_CONFIG_NOSYSTEM"] = "1",
        ["GIT_ATTR_NOSYSTEM"] = "1",
        ["GIT_CONFIG_GLOBAL"] = Path.Combine(scratch, "config"),
        ["XDG_CONFIG_HOME"] = scratch,
        ["GIT_AUTHOR_NAME"] = "dydo",
        ["GIT_AUTHOR_EMAIL"] = "dydo@localhost",
        ["GIT_COMMITTER_NAME"] = "dydo",
        ["GIT_COMMITTER_EMAIL"] = "dydo@localhost"
    };

    private static string CQuoted(string path) =>
        "\"" + path.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"";

    // A scratch directory left behind holds only objects already read; it never changes the answer.
    private static void DeleteScratch(string scratch)
    {
        try
        {
            LinkSafeDelete.DeleteTree(scratch);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }
}
