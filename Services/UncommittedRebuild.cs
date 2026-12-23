namespace DynaDocs.Services;

using DynaDocs.Models;

/// <summary>
/// Turns an uncommitted-work entry back into working files and an index. Restore runs it in the new worktree, and
/// <c>dydo archive clean</c> rehearses it in a scratch folder before it removes anything, so a worktree that could
/// not come back is not removed.
/// </summary>
internal sealed class UncommittedRebuild(string entry, UncommittedManifest manifest, int strip, string path, IReadOnlyDictionary<string, string> location)
{
    /// <summary>Fills the empty worktree at the path, whose files start from <paramref name="start"/>.</summary>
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
    }

    /// <summary>
    /// Rebuilds the entry's tracked work beside the worktree and compares it with what the patches say. Only the
    /// changed files are written, so proving a small edit in a large repository stays small. The other files are plain
    /// copies, already compared by their hashes.
    /// </summary>
    public static void Rehearse(string entry, UncommittedManifest manifest, string worktree, IReadOnlyList<string> tracked)
    {
        var admin = SafeDeleteGit.Require(worktree, "rev-parse", "--absolute-git-dir");
        var scratch = Path.Combine(admin, "dydo-rehearsal-" + Guid.NewGuid().ToString("N"));
        try
        {
            var path = Directory.CreateDirectory(Path.Combine(scratch, "tree")).FullName;
            var objects = UncommittedSnapshot.BorrowObjects(scratch, SafeDeleteGit.Require(worktree, "rev-parse", "--path-format=absolute", "--git-path", "objects"));
            var location = new Dictionary<string, string>
            {
                ["GIT_DIR"] = admin,
                ["GIT_WORK_TREE"] = path,
                ["GIT_INDEX_FILE"] = Path.Combine(scratch, "index"),
                ["GIT_OBJECT_DIRECTORY"] = objects,
                // The files LFS stands in for are compared by their own bytes; nothing is downloaded for that.
                ["GIT_LFS_SKIP_SMUDGE"] = "1",
            };
            var rebuild = new UncommittedRebuild(entry, manifest, 1, path, location);
            var start = rebuild.TreeOfOnly(manifest.Head!, tracked);
            using var expected = UncommittedSnapshot.Of(path, start, entry, manifest, location);
            rebuild.Tracked(start);
            // An attribute file decides how Git reads the others, also while it is untracked itself.
            foreach (var file in manifest.Files!.Where(file => file.Kind != "tracked" && Path.GetFileName(file.Path) == ".gitattributes"))
                rebuild.Copy(file);
            using var rebuilt = UncommittedSnapshot.Take(path, start, location);
            if (!rebuilt.SameTrees(expected))
                throw new InvalidDataException("its work cannot be rebuilt from the archive exactly as it is, as with a submodule moved to another commit and not staged; stage or commit it first");
        }
        finally
        {
            LinkSafeDelete.DeleteTree(scratch);
        }
    }

    private void Tracked(string start)
    {
        var working = Index(start, UncommittedArchive.TrackedPatch(entry), strip);
        Git("checkout-index", "--all", "--quiet");
        if (manifest.StagedTree != null)
            Staged(start, working);
        foreach (var file in manifest.Files!.Where(file => file is { Kind: "tracked", Sha256: not null }))
            Copy(file);
        // Its exit code only says that some file differs from the index, which is what is being rebuilt.
        Run("update-index", "-q", "--refresh");
    }

    // A former entry has no staged version, so its index stays at the working one: a file it added stays tracked.
    private void Staged(string start, string working)
    {
        var staged = Index(start, UncommittedArchive.StagedPatch(entry), 1);
        // Tracked with content that was never staged: git add --intent-to-add.
        foreach (var added in Entries("diff-tree", "-r", "--name-only", "--no-renames", "--diff-filter=A", "-z", staged, working).Chunk(200))
            Git(["--literal-pathspecs", "add", "--intent-to-add", "--force", "--", .. added]);
    }

    private string Index(string start, string patch, int leading)
    {
        Git("read-tree", start);
        if (UncommittedSnapshot.HoldsChanges(patch))
            Git(["apply", "--cached", .. UncommittedSnapshot.ApplyOptions, $"-p{leading}", "--", patch]);
        return Git("write-tree");
    }

    // The tree of only these paths of head, and of the attribute files that decide how Git converts them.
    private string TreeOfOnly(string head, IReadOnlyList<string> paths)
    {
        Git("read-tree", head);
        var attributes = Entries("ls-files", "-z", "--", ":(glob)**/.gitattributes");
        var kept = new List<string>();
        foreach (var chunk in paths.Union(attributes).Chunk(200))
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
            : throw new InvalidDataException($"git {args.First(arg => !arg.StartsWith('-'))} failed while rebuilding the entry: {result.Error}");
    }
}
