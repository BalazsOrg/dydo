namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

/// <summary>
/// <c>dydo archive restore</c> for an uncommitted-work entry, the former <c>dydo clean</c>'s entries included: a
/// worktree at the entry's HEAD, on its branch when that is free, with the working files, the staged version, the
/// untracked files, the evidence and the links back. Everything is checked first and what was rebuilt is compared
/// with the entry; a refusal leaves nothing behind.
/// </summary>
internal sealed class UncommittedRestore(SafeDeleteRepository repository, SafeDeleteDependencies dependencies, TextWriter output)
{
    private readonly string _directory = repository.Directory;

    public void Run(string entry, string? requestedBranch, string? requestedPath)
    {
        var manifest = UncommittedArchive.Read(entry);
        var head = manifest.Head!;
        if (!SafeDeleteGit.Read(_directory, "cat-file", "-e", head + "^{commit}").Ok)
            throw new InvalidDataException($"Its commit {head} is no longer in this repository. Fetch a branch that holds it and restore again, or take the files from {entry}");
        using var trees = UncommittedArchive.Prove(entry, _directory, manifest);
        var path = requestedPath == null ? manifest.Worktree! : Path.GetFullPath(requestedPath, _directory);
        SafeDeleteService.CheckRestorePath(repository, path);
        var branch = requestedBranch ?? manifest.Branch;
        var create = branch != null && MustCreate(branch, head, ownName: requestedBranch == null);
        dependencies.Checkpoint("before-restore");
        RestoreUndo.Guard(_directory, output, undo =>
        {
            if (create)
                undo.CreateRef("refs/heads/" + branch, head);
            undo.AddWorktree(path, branch ?? head);
            dependencies.Checkpoint("before-reconstruct");
            Fill(entry, path, manifest);
            using var rebuilt = UncommittedSnapshot.Take(path, head);
            if (!rebuilt.SameTrees(trees))
                throw new InvalidDataException("The rebuilt worktree differs from the entry");
        });
        output.WriteLine($"Restored {Path.GetFileName(entry)} to {path}, {(branch == null ? $"detached at {head}" : $"on branch {branch}")}; archive retained");
    }

    // The entry's own branch is often still there, kept because it was not merged. At the entry's HEAD
    // it can be checked out as it is; anywhere else, moving it would overwrite newer work.
    private bool MustCreate(string branch, string head, bool ownName)
    {
        SafeDeleteGit.BranchName(_directory, branch);
        var tip = SafeDeleteGit.Ref(_directory, "refs/heads/" + branch);
        if (tip == null)
            return true;
        if (!ownName || tip != head)
            throw new InvalidDataException($"Restore branch collision: {branch} exists{(ownName ? " and has moved on since the archive" : "")}; name a new one with --branch <new-name>");
        if (repository.Trees.Any(tree => tree.Branch == branch))
            throw new InvalidDataException($"Restore branch collision: {branch} is checked out elsewhere; name a new one with --branch <new-name>");
        return false;
    }

    private static void Fill(string entry, string path, UncommittedManifest manifest)
    {
        Index(path, UncommittedArchive.TrackedPatch(entry));
        SafeDeleteGit.Require(path, "checkout-index", "--all", "--quiet");
        Index(path, UncommittedArchive.StagedPatch(entry));
        // Its exit code only says that some file differs from the index, which is what is being restored.
        SafeDeleteGit.Read(path, "update-index", "-q", "--refresh");
        foreach (var file in manifest.Files!.Where(file => file.Kind != "tracked"))
        {
            var source = LinkSafeDelete.Extended(SafeDeletePaths.Child(Path.Combine(entry, file.Kind), file.Path));
            var target = Target(path, file.Path);
            File.Copy(source, target, overwrite: file.Kind == UncommittedArchive.Working);
            if (SafeDeletePaths.Hash(target) != SafeDeletePaths.Hash(source))
                throw new InvalidDataException($"Restored file differs from the entry: {file.Path}");
        }

        foreach (var link in manifest.Links ?? [])
            if (link.LinksTo == "directory")
                Directory.CreateSymbolicLink(Target(path, link.Path), link.Target);
            else
                File.CreateSymbolicLink(Target(path, link.Path), link.Target);
    }

    private static void Index(string path, string patch)
    {
        SafeDeleteGit.Require(path, "read-tree", "HEAD");
        if (File.Exists(patch))
            SafeDeleteGit.Require(path, ["apply", "--cached", .. UncommittedSnapshot.ApplyOptions, "--", patch]);
    }

    private static string Target(string root, string relativePath)
    {
        var target = SafeDeletePaths.Child(root, relativePath);
        SafeDeletePaths.NoLinks(Path.GetDirectoryName(target)!);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        return LinkSafeDelete.Extended(target);
    }
}
