namespace DynaDocs.Services;

using DynaDocs.Models;

internal sealed class UncommittedSnapshot : IDisposable
{
    private readonly string _scratch;
    private readonly string _directory;
    private int _indexes;


    private UncommittedSnapshot(string directory)
    {
        _directory = directory;
        _scratch = Path.Combine(Where("--absolute-git-dir"), "dydo-snapshot-" + Guid.NewGuid().ToString("N"));
    }

    public string HeadTree { get; private set; } = "";

    public string WorkingTree { get; private set; } = "";

    public string StagedTree { get; private set; } = "";

    public IReadOnlyList<string> Tracked { get; private set; } = [];

    public int Strip { get; private set; } = 1;

    public IReadOnlyList<string> NotHeld { get; private set; } = [];

    public static UncommittedSnapshot Take(string worktree, string head) => Open(worktree, head, snapshot =>
    {
        var index = snapshot.Where("--path-format=absolute", "--git-path", "index");
        snapshot.StagedTree = snapshot.Git(snapshot.CopyOf(index), "write-tree");
        var working = snapshot.CopyOf(index);
        snapshot.ShowHiddenFiles(working);
        snapshot.Git(working, "-c", "core.safecrlf=false", "-c", "core.fsmonitor=false", "add", "-u");
        snapshot.WorkingTree = snapshot.Git(working, "write-tree");
        snapshot.Tracked = [.. snapshot.Changed(snapshot.WorkingTree).Union(snapshot.Changed(snapshot.StagedTree))
            .Union(UnstoredBytes.In(worktree, args => snapshot.Run(working, args)).Select(item => item.Name)).Order(StringComparer.Ordinal)];
    });

    public static UncommittedSnapshot Staged(string record, string head) => Open(record, head, snapshot =>
    {
        var index = Path.Combine(record, "index");
        snapshot.WorkingTree = snapshot.HeadTree;
        snapshot.StagedTree = File.Exists(index) ? snapshot.Git(snapshot.CopyOf(index), "write-tree") : snapshot.HeadTree;
        snapshot.Tracked = [.. snapshot.Changed(snapshot.StagedTree).Order(StringComparer.Ordinal)];
    });

    public static UncommittedSnapshot Of(string directory, string head, string entry, UncommittedManifest manifest) => Open(directory, head, snapshot =>
    {
        if (manifest.StagedTree == null)
        {
            snapshot.StagedTree = snapshot.WorkingTree = snapshot.AppliedAsWritten(UncommittedArchive.TrackedPatch(entry), manifest);
            return;
        }

        snapshot.WorkingTree = snapshot.Applied(UncommittedArchive.TrackedPatch(entry), 1);
        snapshot.StagedTree = snapshot.Applied(UncommittedArchive.StagedPatch(entry), 1);
    });

    public static string BorrowObjects(string scratch, string store)
    {
        var info = Directory.CreateDirectory(Path.Combine(scratch, "objects", "info"));
        File.WriteAllText(Path.Combine(info.FullName, "alternates"), AutomaticMerge.CQuoted(store) + "\n");
        return info.Parent!.FullName;
    }

    public static bool HoldsChanges(string patch) => new FileInfo(patch) is { Exists: true, Length: > 0 };

    public bool SameTrees(UncommittedSnapshot other) =>
        (HeadTree, WorkingTree, StagedTree) == (other.HeadTree, other.WorkingTree, other.StagedTree);

    public byte[] Patch(string tree)
    {
        var patch = Run(null, "diff-tree", "-p", "--binary", "--full-index", "--no-renames", "--no-ext-diff", "--no-textconv",
            "--no-color", "--src-prefix=a/", "--dst-prefix=b/", "--submodule=short", "--unified=3", HeadTree, tree);
        return patch.Ok ? patch.Output : throw new InvalidDataException($"git could not write its changes as a patch: {patch.Error}");
    }

    public void Dispose()
    {
        try
        {
            LinkSafeDelete.DeleteTree(_scratch);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static UncommittedSnapshot Open(string directory, string head, Action<UncommittedSnapshot> read)
    {
        var snapshot = new UncommittedSnapshot(directory);
        try
        {
            BorrowObjects(snapshot._scratch, snapshot.Where("--path-format=absolute", "--git-path", "objects"));
            snapshot.HeadTree = snapshot.Where("--verify", "--end-of-options", head + "^{tree}");
            read(snapshot);
            return snapshot;
        }
        catch
        {
            snapshot.Dispose();
            throw;
        }
    }

    private string AppliedAsWritten(string patch, UncommittedManifest manifest)
    {
        var listed = manifest.Files!.Where(file => file.Kind == "tracked").Select(file => file.Path).ToHashSet(StringComparer.Ordinal);
        Strip = HoldsChanges(patch) ? PrefixDepth(patch) : 1;
        var tree = Applied(patch, Strip);
        var changed = Changed(tree).ToHashSet(StringComparer.Ordinal);
        NotHeld = [.. listed.Except(changed).Order(StringComparer.Ordinal)];
        return changed.IsSubsetOf(listed) ? tree : throw new InvalidDataException("tracked.patch does not apply to the files its entry lists");
    }

    private static int PrefixDepth(string patch)
    {
        const string header = "diff --git ";
        string? names = null;
        foreach (var line in File.ReadLines(patch, System.Text.Encoding.Latin1))
        {
            if (line.StartsWith(header, StringComparison.Ordinal))
            {
                names = line[header.Length..];
                var middle = names.Length / 2;
                if (names[middle] == ' ' && names[..middle] == names[(middle + 1)..])
                    return 0;
            }
            else if (names != null && (line.StartsWith("rename from ", StringComparison.Ordinal) || line.StartsWith("copy from ", StringComparison.Ordinal)))
                return names.StartsWith(line[(line.IndexOf(" from ", StringComparison.Ordinal) + 6)..] + " ", StringComparison.Ordinal) ? 0 : 1;
        }

        return 1;
    }

    private string Applied(string patch, int strip)
    {
        if (!HoldsChanges(patch))
            return HeadTree;
        var index = NewIndex();
        Git(index, "read-tree", HeadTree);
        Git(index, ["apply", "--cached", .. ApplyOptions, $"-p{strip}", "--", patch]);
        return Git(index, "write-tree");
    }

    public static readonly string[] ApplyOptions = ["--whitespace=nowarn", "--no-ignore-whitespace"];

    private IEnumerable<string> Changed(string tree)
    {
        var changed = Run(null, "diff-tree", "-r", "--name-only", "--no-renames", "-z", HeadTree, tree);
        return changed.Ok ? changed.Entries : throw new InvalidDataException($"git could not list its changes: {changed.Error}");
    }

    // QUIRK(Git): status and add pass over a file marked assume-unchanged or skip-worktree, whatever was edited in it.
    private void ShowHiddenFiles(string index)
    {
        var listed = Run(index, "ls-files", "-v", "-z");
        if (!listed.Ok)
            throw new InvalidDataException($"git could not list its files: {listed.Error}");
        foreach (var entry in listed.Entries.Where(entry => char.IsAsciiLetterLower(entry[0]) || entry[0] == 'S'))
        {
            var path = entry[2..];
            var skipped = char.ToUpperInvariant(entry[0]) == 'S';
            var file = new FileInfo(Path.Combine(_directory, path));
            if (skipped && !file.Exists && file.LinkTarget == null)
                continue;
            Git(index, "update-index", "--no-assume-unchanged", "--", path);
            if (skipped)
                Git(index, "update-index", "--no-skip-worktree", "--", path);
        }
    }

    // QUIRK(Git): it trusts a file's cached state only when the index is newer than the file.
    private string CopyOf(string index)
    {
        var copy = NewIndex();
        if (File.Exists(index))
        {
            var written = File.GetLastWriteTimeUtc(index);
            File.Copy(index, copy);
            File.SetLastWriteTimeUtc(copy, written);
        }

        return copy;
    }

    private string Where(params string[] args)
    {
        var result = SafeDeleteGit.Read(_directory, ["rev-parse", .. args]);
        return result.Ok ? result.Text.TrimEnd('\r', '\n') : throw new InvalidDataException($"git rev-parse failed: {result.Error}");
    }

    private string NewIndex() => Path.Combine(_scratch, $"index-{_indexes++}");

    private string Git(string? index, params string[] args)
    {
        var result = Run(index, args);
        if (!result.Ok)
            throw new InvalidDataException($"git {args.First(arg => !arg.StartsWith('-') && !arg.StartsWith("core.", StringComparison.Ordinal))} failed: {result.Error}");
        return result.Text.Trim();
    }

    private GitResult Run(string? index, params string[] args)
    {
        var environment = new Dictionary<string, string> { ["GIT_OBJECT_DIRECTORY"] = Path.Combine(_scratch, "objects") };
        if (index != null)
            environment["GIT_INDEX_FILE"] = index;
        // QUIRK(Git): in a sparse checkout, add passes over a file outside the chosen folders, whatever was edited in it.
        return GitRunner.RunIsolated(_directory, environment, ["-c", "core.sparseCheckout=false", .. args]);
    }
}
