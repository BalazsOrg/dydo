namespace DynaDocs.Services;

internal sealed record AutomaticMerge(string? Tree, IReadOnlyList<string> Conflicts, string? Error)
{
    private static readonly Dictionary<string, string> NoEnvironment = [];

    public static AutomaticMerge Of(string repository, string first, string second, string? mergeBase = null) =>
        Read(InScratch(repository, git => git("", ["merge-tree", "--write-tree", "--no-messages", "--name-only", .. mergeBase == null ? Array.Empty<string>() : [$"--merge-base={mergeBase}"], first, second])));

    public static (IReadOnlyList<(string Status, string Path)> Changes, string? File, string? Error) Contents(string repository, string first, string second, string path)
    {
        IReadOnlyList<(string, string)> changes = [];
        string? file = null;
        var last = InScratch(repository, git =>
        {
            var merge = git("", ["merge-tree", "--write-tree", "--no-messages", first, second]);
            if (!merge.Ok)
                return merge;
            var tree = merge.Text.Trim();
            var diff = git("", ["diff-tree", "-r", "-z", "--no-renames", "--ignore-submodules=none", "--name-status", first, tree]);
            if (!diff.Ok)
                return diff;
            changes = [.. diff.Text.Split('\0', StringSplitOptions.RemoveEmptyEntries).Chunk(2).Select(entry => (entry[0], entry[1]))];
            var listed = git("", ["ls-tree", "--name-only", tree, "--", path]);
            if (!listed.Ok || listed.Text.Length == 0)
                return listed;
            var text = git("", ["cat-file", "blob", $"{tree}:{path}"]);
            file = text.Text;
            return text;
        });
        return last.Ok ? (changes, file, null) : ([], null, Why(last));
    }

    public static (IReadOnlyList<string?> Trees, string? Error) Undone(string repository, string commit, string before, IReadOnlyList<string> on)
    {
        var merges = InScratch(repository, git => git(string.Concat(on.Select(one => $"{commit} -- {one} {before}\n")), ["merge-tree", "--stdin", "--no-messages", "--name-only"]));
        var trees = merges.Ok ? TreesOf(merges.Text) : [];
        return trees.Count == on.Count ? (trees, null) : ([], Why(merges));
    }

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

    private static GitResult InScratch(string repository, Func<Func<string, string[], GitResult>, GitResult> ask)
    {
        var store = GitRunner.RunIsolated(repository, NoEnvironment, "rev-parse", "--path-format=absolute", "--git-path", "objects");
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

    // QUIRK(Git): a union driver needs no config, so attributes read from any place can resolve a change away.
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
        File.WriteAllText(Path.Combine(bare, "objects", "info", "alternates"), CQuoted(store) + "\n");
        isolated["GIT_DIR"] = bare;
        return ask((input, arguments) => GitRunner.RunIsolatedWithInput(bare, isolated, input, arguments));
    }

    private static Dictionary<string, string> ScratchEnvironment(string scratch) => new()
    {
        ["GIT_CONFIG_NOSYSTEM"] = "1",
        ["GIT_ATTR_NOSYSTEM"] = "1",
        ["GIT_CONFIG_GLOBAL"] = Path.Combine(scratch, "config"),
        ["XDG_CONFIG_HOME"] = scratch
    };

    internal static string CQuoted(string path) =>
        "\"" + path.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n") + "\"";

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
