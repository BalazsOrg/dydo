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
        Read(InScratch(repository, git => git("", ["merge-tree", "--write-tree", "--no-messages", "--name-only", first, second])));

    /// <summary>
    /// What a clean merge changes on <paramref name="first"/>: each entry git's status letter and its path, or both paths of a file
    /// git sees as moved (<c>R</c>); and the text of its file at <paramref name="path"/>, null when it holds none. Read here, since
    /// its objects go with the scratch.
    /// </summary>
    public static (IReadOnlyList<string[]> Changes, string? File, string? Error) Contents(string repository, string first, string second, string path)
    {
        List<string[]> changes = [];
        string? file = null;
        var last = InScratch(repository, git =>
        {
            var merge = git("", ["merge-tree", "--write-tree", "--no-messages", first, second]);
            if (!merge.Ok)
                return merge;
            var tree = merge.Text.Trim();
            // -l0: git tells moves among any number of files, not only below its limit.
            var diff = git("", ["diff-tree", "-r", "-z", "--find-renames=50%", "-l0", "--ignore-submodules=none", "--name-status", first, tree]);
            if (!diff.Ok)
                return diff;
            changes = Entries(diff.Text);
            var listed = git("", ["ls-tree", "--name-only", tree, "--", path]);
            if (!listed.Ok || listed.Text.Length == 0)
                return listed;
            var text = git("", ["cat-file", "blob", $"{tree}:{path}"]);
            file = text.Text;
            return text;
        });
        return last.Ok ? (changes, file, null) : ([], null, Why(last));
    }

    // NUL ends every field: a status and a path, or R with its score and two paths.
    private static List<string[]> Entries(string output)
    {
        var fields = output.Split('\0', StringSplitOptions.RemoveEmptyEntries);
        var entries = new List<string[]>();
        for (var at = 0; at < fields.Length;)
        {
            var paths = fields[at].StartsWith('R') ? 2 : 1;
            entries.Add([fields[at][..1], .. fields[(at + 1)..(at + 1 + paths)]]);
            at += 1 + paths;
        }
        return entries;
    }

    /// <summary>
    /// The tree each of <paramref name="on"/> would have after a <c>git revert</c> of <paramref name="commit"/>, whose
    /// first parent is <paramref name="before"/>; null where that conflicts. Needs git 2.40.
    /// </summary>
    public static (IReadOnlyList<string?> Trees, string? Error) Undone(string repository, string commit, string before, IReadOnlyList<string> on)
    {
        var merges = InScratch(repository, git => git(string.Concat(on.Select(one => $"{commit} -- {one} {before}\n")), ["merge-tree", "--stdin", "--no-messages", "--name-only"]));
        var trees = merges.Ok ? TreesOf(merges.Text) : [];
        return trees.Count == on.Count ? (trees, null) : ([], Why(merges));
    }

    // Each merge gives 1 and its tree when clean, or 0, a tree and the conflicting paths; an empty entry ends it.
    private static List<string?> TreesOf(string output)
    {
        var trees = new List<string?>();
        var entries = output.Split('\0');
        for (var i = 0; i + 1 < entries.Length; i++)
        {
            trees.Add(entries[i] == "1" ? entries[i + 1] : null);
            i = Array.IndexOf(entries, "", i);
            if (i < 0)
                break;
        }
        return trees;
    }

    private static string Why(GitResult merge) => string.IsNullOrEmpty(merge.Error) ? $"git exited {merge.ExitCode}" : merge.Error;

    // Hands git in the scratch repository, called with its input and arguments, to ask; a failure around it reads as git's own.
    private static GitResult InScratch(string repository, Func<Func<string, string[], GitResult>, GitResult> ask)
    {
        var store = GitRunner.RunIsolated(repository, NoEnvironment, "rev-parse", "--path-format=absolute", "--git-path", "objects");
        // The scratch repository can read the borrowed objects only in their own format, SHA-1 or SHA-256.
        var format = GitRunner.RunIsolated(repository, NoEnvironment, "rev-parse", "--show-object-format");
        if (new[] { store, format }.FirstOrDefault(result => !result.Ok) is { } failed)
            return failed;

        var scratch = Path.Combine(Path.GetTempPath(), "dydo-merge-tree-" + Guid.NewGuid().ToString("N"));
        try
        {
            return Isolated(scratch, store.Text.Trim(), format.Text.Trim(), ask);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new GitResult(-1, [], $"its scratch repository {scratch} failed: {ex.Message}");
        }
        finally
        {
            DeleteScratch(scratch);
        }
    }

    // The tree comes first; a conflicted merge, exit 1, names each conflicting path after it.
    private static AutomaticMerge Read(GitResult merge)
    {
        var lines = merge.Text.ReplaceLineEndings("\n").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        return merge.ExitCode switch
        {
            0 when lines is [var tree] => new AutomaticMerge(tree, [], null),
            1 when lines.Length > 0 => new AutomaticMerge(null, lines[1..], null),
            _ => new AutomaticMerge(null, [], Why(merge))
        };
    }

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
    private static GitResult Isolated(string scratch, string store, string objectFormat, Func<Func<string, string[], GitResult>, GitResult> ask)
    {
        var bare = Path.Combine(scratch, "repo.git");
        Directory.CreateDirectory(scratch);
        var isolated = ScratchEnvironment(scratch);
        File.WriteAllText(isolated["GIT_CONFIG_GLOBAL"], "");
        var init = GitRunner.RunIsolated(scratch, isolated, "init", "--bare", "--quiet", "--template=",
            $"--object-format={objectFormat}", bare);
        if (!init.Ok)
            return init;
        // One path per line; quoted, a path holding a quote, a backslash or a newline survives intact.
        File.WriteAllText(Path.Combine(bare, "objects", "info", "alternates"), CQuoted(store) + "\n");
        isolated["GIT_DIR"] = bare;
        return ask((input, arguments) => GitRunner.RunIsolatedWithInput(bare, isolated, input, arguments));
    }

    /// <summary>The variables the scratch git runs with, on top of an environment stripped of every <c>GIT_*</c>.</summary>
    private static Dictionary<string, string> ScratchEnvironment(string scratch) => new()
    {
        ["GIT_CONFIG_NOSYSTEM"] = "1",
        ["GIT_ATTR_NOSYSTEM"] = "1",
        ["GIT_CONFIG_GLOBAL"] = Path.Combine(scratch, "config"),
        ["XDG_CONFIG_HOME"] = scratch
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
