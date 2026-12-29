namespace DynaDocs.Services;

using DynaDocs.Models;

/// <summary>
/// Turns an uncommitted-work entry back into working files and an index, and checks the result. Restore runs both in the
/// new worktree, and <c>dydo archive clean</c> rehearses both in a scratch folder before it removes anything.
/// The check compares what the entry holds, the staged tree and each file's own bytes, and never asks git
/// whether a file changed: git answers that through line endings, filters and attributes, which may differ by then.
/// </summary>
internal sealed class UncommittedRebuild(string entry, UncommittedManifest manifest, int strip, string path, IReadOnlyDictionary<string, string> location)
{
    private string _working = "";
    private string _index = "";

    /// <summary>Submodules that stood at another commit than the staged one, with that commit. Their own remotes hold it.</summary>
    public IReadOnlyList<(string Path, string Commit)> MovedSubmodules { get; private set; } = [];

    /// <summary>Why git could not check files out the usual way, or null; they are then written as the repository stores them.</summary>
    public string? FilterFailure { get; private set; }

    /// <summary>Fills the empty worktree at the path, whose files start from <paramref name="start"/>, and checks it.</summary>
    public void Fill(string start)
    {
        Tracked(start);
        foreach (var file in manifest.Files!.Where(file => file.Kind != "tracked"))
            Copy(file);
        foreach (var link in manifest.Links ?? [])
            if (link.LinksTo == "directory")
                Directory.CreateSymbolicLink(Target(link.Path), link.Target);
            else
                File.CreateSymbolicLink(Target(link.Path), link.Target);
        // Once every file is there: an untracked .gitattributes decides whether Git finds a file changed, and Git does not look
        // again at one it has recorded as unchanged. The exit code only says that some file differs from the index.
        Run("update-index", "-q", "--refresh");
        Verify();
    }

    /// <summary>
    /// Rebuilds the entry's tracked work as restore will, in a worktree of its own that has none of the original's private
    /// settings. Only the listed files are written, so proving a small edit in a large repository stays small; the check
    /// looks at the listed files only, here and in restore. The other files are plain copies, already compared by their hashes.
    /// </summary>
    public static void Rehearse(string entry, UncommittedManifest manifest, string directory, IReadOnlyList<string> tracked)
    {
        var scratch = Path.Combine(SafeDeleteGit.Require(directory, "rev-parse", "--absolute-git-dir"), "dydo-rehearsal-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = Directory.CreateDirectory(Path.Combine(scratch, "tree")).FullName;
            var admin = Directory.CreateDirectory(Path.Combine(scratch, "admin")).FullName;
            File.WriteAllText(Path.Combine(admin, "HEAD"), manifest.Head + "\n");
            File.WriteAllText(Path.Combine(admin, "commondir"), SafeDeleteGit.Require(directory, "rev-parse", "--path-format=absolute", "--git-common-dir") + "\n");
            var location = new Dictionary<string, string>
            {
                ["GIT_DIR"] = admin,
                ["GIT_WORK_TREE"] = path,
                ["GIT_OBJECT_DIRECTORY"] = UncommittedSnapshot.BorrowObjects(scratch, SafeDeleteGit.Require(directory, "rev-parse", "--path-format=absolute", "--git-path", "objects")),
                // The files LFS stands in for are compared by their own bytes; nothing is downloaded for that.
                ["GIT_LFS_SKIP_SMUDGE"] = "1",
            };
            var rebuild = new UncommittedRebuild(entry, manifest, 1, path, location);
            rebuild.Tracked(rebuild.TreeOfOnly(manifest.Head!, tracked));
            rebuild.Verify();
        }
        finally
        {
            LinkSafeDelete.DeleteTree(scratch);
        }
    }

    private void Tracked(string start)
    {
        _index = _working = Index(start, UncommittedArchive.TrackedPatch(entry), strip);
        CheckOut();
        if (manifest.StagedTree != null)
            Staged(start);
        foreach (var file in manifest.Files!.Where(file => file is { Kind: "tracked", Sha256: not null }))
            Copy(file);
    }

    // A required filter that cannot run, such as a locked git-crypt or a missing Git LFS, ends the whole checkout. It must
    // not keep the entry's work back: the changed files have their own bytes, and the others are in the commit.
    private void CheckOut()
    {
        var checkedOut = Run("checkout-index", "--all", "--quiet");
        if (checkedOut.Ok)
            return;
        var filters = Run("config", "--name-only", "-z", "--get-regexp", @"^filter\..*\.(smudge|process|required)$");
        if (filters.Entries.Length == 0)
            throw new InvalidDataException($"git could not write the entry's files: {checkedOut.Error}");
        var off = filters.Entries.Distinct().SelectMany(key => new[] { "-c", key + (key.EndsWith(".required", StringComparison.Ordinal) ? "=false" : "=") });
        Git([.. off, "checkout-index", "--all", "--force", "--quiet"]);
        FilterFailure = checkedOut.Error.Split('\n')[0];
    }

    // A former entry has no staged version, so its index stays at the working one: a file it added stays tracked.
    private void Staged(string start)
    {
        _index = Index(start, UncommittedArchive.StagedPatch(entry), 1);
        // Tracked with content that was never staged: git add --intent-to-add.
        foreach (var added in Entries("diff-tree", "-r", "--name-only", "--no-renames", "--diff-filter=A", "-z", _index, _working).Chunk(200))
            Git(["--literal-pathspecs", "add", "--intent-to-add", "--force", "--", .. added]);
        // ":<mode> <mode> <commit> <commit> <status>", then the path.
        MovedSubmodules = [.. Entries("diff-tree", "-r", "--no-renames", "--diff-filter=M", "-z", _index, _working).Chunk(2)
            .Select(change => (Fields: change[0].Split(' '), Path: change[1])).Where(change => change.Fields[1] == "160000")
            .Select(change => (change.Path, change.Fields[3]))];
    }

    private void Verify()
    {
        if (Git("write-tree") != _index)
            throw new InvalidDataException("The rebuilt index differs from the entry");
        var tracked = manifest.Files!.Where(file => file.Kind == "tracked").ToList();
        var kept = tracked.Select(file => file.Path).Chunk(200)
            .SelectMany(paths => Entries(["--literal-pathspecs", "ls-tree", "-r", "-z", _working, "--", .. paths]))
            .Select(line => line.Split('\t', 2)).ToDictionary(line => line[1], line => line[0].Split(' '), StringComparer.Ordinal);
        var elsewhere = manifest.Files!.Where(file => file.Kind != "tracked").Select(file => file.Path)
            .Concat((manifest.Links ?? []).Select(link => link.Path)).ToHashSet(StringComparer.Ordinal);
        if (tracked.FirstOrDefault(file => !AsKept(file, kept.GetValueOrDefault(file.Path), elsewhere)) is { } differs)
            throw new InvalidDataException($"The rebuilt file differs from the entry: {differs.Path}");
    }

    private bool AsKept(UncommittedFile file, string[]? kept, HashSet<string> elsewhere)
    {
        var info = new FileInfo(LinkSafeDelete.Extended(Path.Combine(path, file.Path)));
        var link = ArchivePlan.LinkOnPath(path, file.Path);
        if (kept == null)
            return elsewhere.Contains(file.Path) || !info.Exists || link != null;
        return kept[0] switch
        {
            "160000" => true, // a submodule: its checkout was never the entry's
            "120000" => (link?.Path == file.Path ? link.Target : File.ReadAllText(info.FullName)) == Run("cat-file", "blob", kept[2]).Text,
            _ => info.Exists && link == null && (file.Sha256 == null || SafeDeletePaths.Hash(info.FullName) == file.Sha256),
        };
    }

    private string Index(string start, string patch, int leading)
    {
        Git("read-tree", start);
        if (UncommittedSnapshot.HoldsChanges(patch))
            Git(["apply", "--cached", .. UncommittedSnapshot.ApplyOptions, $"-p{leading}", "--", patch]);
        return Git("write-tree");
    }

    private string TreeOfOnly(string head, IReadOnlyList<string> paths)
    {
        Git("read-tree", head);
        var kept = new List<string>();
        foreach (var chunk in paths.Chunk(200))
            foreach (var line in Entries(["--literal-pathspecs", "ls-files", "--stage", "-z", "--", .. chunk]))
            {
                var tab = line.IndexOf('\t', StringComparison.Ordinal);
                var fields = line[..tab].Split(' ');
                kept.AddRange(["--cacheinfo", $"{fields[0]},{fields[1]},{line[(tab + 1)..]}"]);
            }

        Git("read-tree", "--empty");
        foreach (var chunk in kept.Chunk(400))
            Git(["update-index", "--add", .. chunk]);
        return Git("write-tree");
    }

    private void Copy(UncommittedFile file)
    {
        var source = UncommittedArchive.CopyOf(entry, file);
        var target = Target(file.Path);
        File.Copy(source, target, overwrite: file.Kind == "tracked");
        if (SafeDeletePaths.Hash(target) != SafeDeletePaths.Hash(source))
            throw new InvalidDataException($"Restored file differs from the entry: {file.Path}");
    }

    private string Target(string relativePath)
    {
        var target = SafeDeletePaths.Child(path, relativePath);
        SafeDeletePaths.NoLinks(Path.GetDirectoryName(target)!);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        return LinkSafeDelete.Extended(target);
    }

    private GitResult Run(params string[] args) => GitRunner.RunIsolated(path, location, args);

    private string[] Entries(params string[] args)
    {
        var result = Run(args);
        return result.Ok ? result.Entries : throw new InvalidDataException($"git could not list the entry's files: {result.Error}");
    }

    private string Git(params string[] args)
    {
        var result = Run(args);
        return result.Ok ? result.Text.Trim()
            : throw new InvalidDataException($"git {args.First(arg => !arg.StartsWith('-') && !arg.StartsWith("filter.", StringComparison.Ordinal))} failed while rebuilding the entry: {result.Error}");
    }
}
