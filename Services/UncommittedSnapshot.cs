namespace DynaDocs.Services;

using DynaDocs.Models;

/// <summary>
/// A worktree's tracked work as git trees: <see cref="HeadTree"/>, the working version of every tracked
/// file (<see cref="WorkingTree"/>) and the staged version (<see cref="StagedTree"/>). Two equal
/// snapshots hold the same tracked work, and a patch is proved by applying it to HEAD and comparing trees.
/// The index is a copy and every object written goes to a scratch store that borrows the real one, so a
/// snapshot changes nothing the repository holds. The scratch is in the worktree's own git folder, which goes when
/// the tree does. Files hidden by assume-unchanged or skip-worktree are read too.
/// </summary>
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

    /// <summary>
    /// Every path whose working or staged version differs from HEAD, or whose own bytes Git would not write again
    /// (<see cref="UnstoredBytes"/>), worktree-relative with forward slashes.
    /// </summary>
    public IReadOnlyList<string> Tracked { get; private set; } = [];

    /// <summary>How many leading folders <c>git apply</c> drops from the paths of the entry's <c>tracked.patch</c>.</summary>
    public int Strip { get; private set; } = 1;

    /// <summary>Paths a former entry lists as changed though its patch holds no change for them.</summary>
    public IReadOnlyList<string> NotHeld { get; private set; } = [];

    /// <summary>Reads <paramref name="worktree"/>; throws <see cref="InvalidDataException"/> when git cannot say what it holds.</summary>
    public static UncommittedSnapshot Take(string worktree, string head) => Open(worktree, head, snapshot =>
    {
        var index = snapshot.Where("--path-format=absolute", "--git-path", "index");
        snapshot.StagedTree = snapshot.Git(snapshot.CopyOf(index), "write-tree");
        var working = snapshot.CopyOf(index);
        snapshot.ShowHiddenFiles(working);
        snapshot.Git(working, "-c", "core.safecrlf=false", "-c", "core.fsmonitor=false", "add", "-u");
        snapshot.WorkingTree = snapshot.Git(working, "write-tree");
        snapshot.Tracked = [.. snapshot.Changed(snapshot.WorkingTree).Union(snapshot.Changed(snapshot.StagedTree))
            .Union(UnstoredBytes.In(worktree, args => snapshot.Run(working, args))).Order(StringComparer.Ordinal)];
    });

    /// <summary>What is staged in a worktree whose folder is gone, read from <paramref name="record"/>, git's own folder for it.</summary>
    public static UncommittedSnapshot Staged(string record, string head) => Open(record, head, snapshot =>
    {
        var index = Path.Combine(record, "index");
        snapshot.WorkingTree = snapshot.HeadTree;
        // No index at all is a worktree that never checked anything out.
        snapshot.StagedTree = File.Exists(index) ? snapshot.Git(snapshot.CopyOf(index), "write-tree") : snapshot.HeadTree;
        snapshot.Tracked = [.. snapshot.Changed(snapshot.StagedTree).Order(StringComparer.Ordinal)];
    });

    /// <summary>The trees an archive entry's patches make of <paramref name="head"/>.</summary>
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

    /// <summary>An object store in <paramref name="scratch"/> that reads <paramref name="store"/> and writes only to itself.</summary>
    public static string BorrowObjects(string scratch, string store)
    {
        var info = Directory.CreateDirectory(Path.Combine(scratch, "objects", "info"));
        File.WriteAllText(Path.Combine(info.FullName, "alternates"), AutomaticMerge.CQuoted(store) + "\n");
        return info.Parent!.FullName;
    }

    /// <summary>Whether there is a patch and it changes something; <c>git apply</c> refuses an empty file.</summary>
    public static bool HoldsChanges(string patch) => new FileInfo(patch) is { Exists: true, Length: > 0 };

    public bool SameTrees(UncommittedSnapshot other) =>
        (HeadTree, WorkingTree, StagedTree) == (other.HeadTree, other.WorkingTree, other.StagedTree);

    /// <summary>
    /// HEAD to <paramref name="tree"/> as a patch <c>git apply</c> reads. Every option the user's diff
    /// configuration could bend (textconv, external diff, prefixes, color, renames) is pinned.
    /// </summary>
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
            // Only copies are in there; a scratch folder left behind loses nothing.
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

    // The former dydo clean wrote its patch under the user's diff settings, so its paths may have no a/ and b/ to drop.
    // The paths it changes must still be ones the entry lists.
    private string AppliedAsWritten(string patch, UncommittedManifest manifest)
    {
        var listed = manifest.Files!.Where(file => file.Kind == "tracked").Select(file => file.Path).ToHashSet(StringComparer.Ordinal);
        Strip = HoldsChanges(patch) ? PrefixDepth(patch) : 1;
        var tree = Applied(patch, Strip);
        var changed = Changed(tree).ToHashSet(StringComparer.Ordinal);
        NotHeld = [.. listed.Except(changed).Order(StringComparer.Ordinal)];
        return changed.IsSubsetOf(listed) ? tree : throw new InvalidDataException("tracked.patch does not apply to the files its entry lists");
    }

    // "diff --git" names a file twice. With prefixes the two never read the same; without them they do, except in a
    // rename, which names the old path again on a line of its own.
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

    /// <summary>What keeps the user's <c>apply.*</c> settings from changing the bytes a patch restores.</summary>
    public static readonly string[] ApplyOptions = ["--whitespace=nowarn", "--no-ignore-whitespace"];

    private IEnumerable<string> Changed(string tree)
    {
        var changed = Run(null, "diff-tree", "-r", "--name-only", "--no-renames", "-z", HeadTree, tree);
        return changed.Ok ? changed.Entries : throw new InvalidDataException($"git could not list its changes: {changed.Error}");
    }

    // A file marked assume-unchanged or skip-worktree hides its edits from git status and git add. A
    // skip-worktree file that is absent stays marked: a sparse checkout never wrote it.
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

    // The copy keeps the original's time: git trusts a file's cached state only when the index is newer than the file.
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
