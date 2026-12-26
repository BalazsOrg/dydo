namespace DynaDocs.Services;

/// <summary>
/// <c>dydo archive restore</c> for an uncommitted-work entry, the former <c>dydo clean</c>'s entries included: a
/// worktree at the entry's HEAD, on its branch when that is free, with the working files, the staged version, the
/// untracked files, the evidence and the links back. Everything is checked first and what was rebuilt is compared
/// with the entry; a refusal leaves nothing behind.
/// </summary>
internal sealed class UncommittedRestore(SafeDeleteRepository repository, SafeDeleteDependencies dependencies, TextWriter output)
{
    private readonly string _directory = repository.Directory;

    public void Run(string entry, string? requestedBranch, string? requestedPath, bool remote)
    {
        if (remote)
            throw new InvalidDataException("An uncommitted-work entry holds no remote branch; restore it without --remote");
        var manifest = UncommittedArchive.Read(entry);
        var head = manifest.Head!;
        if (!SafeDeleteGit.Read(_directory, "cat-file", "-e", head + "^{commit}").Ok)
            throw new InvalidDataException($"Its commit {head} is no longer in this repository. Fetch a branch that holds it and restore again");
        using var trees = UncommittedArchive.Prove(entry, _directory, manifest);
        var path = requestedPath == null ? manifest.Worktree! : Path.GetFullPath(requestedPath, _directory);
        SafeDeleteService.CheckRestorePath(repository, path);
        var branch = requestedBranch ?? manifest.Branch;
        var create = branch != null && MustCreate(branch, head, ownName: requestedBranch == null);
        var commits = (manifest.Commits ?? []).Where(commit => commit != head)
            .Select((commit, index) => (commit, $"refs/dydo-restored/{Path.GetFileName(entry)}/commit-{index:D4}"))
            .Where(kept => SafeDeleteGit.Ref(_directory, kept.Item2) == null).ToList();
        dependencies.Checkpoint("before-restore");
        var rebuild = new UncommittedRebuild(entry, manifest, trees.Strip, path, SafeDeleteGit.Environment);
        // What the rebuild writes at a name. Where a tracked link leads stands only in the working tree's blob.
        (string? Copy, string? Link) Written(string name)
        {
            var copy = manifest.Files!.Where(file => file.Path == name).Select(file => UncommittedArchive.CopyOf(entry, file)).FirstOrDefault(File.Exists);
            var link = manifest.Links?.FirstOrDefault(link => link.Path == name)?.Target;
            if (copy == null && link == null && SafeDeleteGit.Read(_directory, "cat-file", "blob", $"{manifest.WorkingTree}:{name}") is { Ok: true } blob)
                link = blob.Text;
            return (copy, link);
        }

        RestoreUndo.Guard(_directory, output, undo =>
        {
            if (create)
                undo.CreateRef("refs/heads/" + branch, head);
            undo.AddWorktree(path, branch ?? head, Written);
            dependencies.Checkpoint("before-reconstruct");
            rebuild.Fill(head);
            foreach (var (commit, name) in commits)
                undo.CreateRef(name, commit);
        });
        output.WriteLine($"Restored {Path.GetFileName(entry)} to {WorktreeEntry.OneLine(path)}, {(branch == null ? $"detached at {head}" : $"on branch {WorktreeEntry.OneLine(branch)}")}; archive retained");
        if (manifest.WorkingTree == null && manifest.Files!.Any(file => file.Kind == "tracked"))
            output.WriteLine("  this entry is the former dydo clean's: it holds Git's version of changed files, so line endings and text a filter, textconv or ident changes can differ");
        foreach (var missing in trees.NotHeld)
            output.WriteLine($"  NOT RESTORED {WorktreeEntry.OneLine(missing)}: the entry lists it as changed but holds no change for it");
        if (rebuild.FilterFailure != null)
            output.WriteLine($"  a Git filter could not run ({WorktreeEntry.OneLine(rebuild.FilterFailure)}): unchanged files under it are as the repository stores them; once it works, delete each and check it out again");
        foreach (var (submodule, commit) in rebuild.MovedSubmodules)
            output.WriteLine($"  submodule {WorktreeEntry.OneLine(submodule)} stood at {commit}, which was not staged");
        foreach (var (commit, name) in commits)
            output.WriteLine($"  {name} {commit}");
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
}
