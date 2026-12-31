namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

internal sealed partial class SafeDeleteService
{
    internal int List() => Execute(() =>
    {
        var repository = new SafeDeleteRepository(directory);
        SafeDeletePaths.NoLinks(repository.Root);
        var (any, damaged) = ArchiveCleanup.OpenToRead(repository).List(output);
        foreach (var entry in Directory.Exists(repository.Root) ? Directory.EnumerateDirectories(repository.Root) : [])
        {
            var id = Path.GetFileName(entry);
            if (id == UncommittedArchive.FolderName) continue;
            any++;
            if (!Describe(repository, id)) damaged++;
        }
        output.WriteLine(any > 0 ? "Restore one with dydo archive restore <id>" : "No archives");
        if (damaged > 0) throw new InvalidDataException($"{damaged} archive entr{(damaged == 1 ? "y" : "ies")} could not be read");
    }, "nothing was changed");

    private bool Describe(SafeDeleteRepository repository, string id)
    {
        if (id.StartsWith('.')) { output.WriteLine($"{id}: incomplete/unpublished; retained"); return true; }
        try
        {
            SafeDeleteStore.Describe(output, new SafeDeleteStore(repository.Root, output).Load(id));
            return true;
        }
        catch (Exception ex) when (ArchiveFailure.Expected(ex))
        {
            output.WriteLine($"{id}: cannot be read: {ex.Message}; retained");
            return false;
        }
    }

    internal int Restore(string id, string? requestedBranch, string? requestedPath, bool remote) => Execute(() =>
    {
        var repository = new SafeDeleteRepository(directory);
        var store = new SafeDeleteStore(repository.Root, output);
        SafeDeletePaths.NoLinks(repository.Root);
        var uncommitted = ArchiveCleanup.OpenToRead(repository);
        if (!Directory.Exists(repository.Root) && !uncommitted.Exists) throw new InvalidDataException("Archive root is absent");
        using var held = store.Lock();
        if (uncommitted.Find(id) is { } work)
        {
            try { new UncommittedRestore(repository, dependencies, output).Run(work, requestedBranch, requestedPath, remote); }
            catch (Exception ex) when (ArchiveFailure.Expected(ex)) { throw new InvalidDataException($"{ex.Message}; its files are in {work}", ex); }
            return;
        }
        var manifest = store.Load(id);
        try { RestoreVerified(repository, store, manifest, requestedBranch, requestedPath, remote); }
        catch (InvalidDataException ex) when (manifest.Worktree != null)
        {
            throw new InvalidDataException($"{ex.Message}; the archived files are in {Path.Combine(repository.Root, id, "files")}", ex);
        }
    }, "the archive is unchanged");

    private void RestoreVerified(SafeDeleteRepository repository, SafeDeleteStore store, SafeDeleteManifest manifest, string? requestedBranch, string? requestedPath, bool remote)
    {
        var id = manifest.Id;
        var entry = SafeDeletePaths.Child(repository.Root, id);
        var (branch, path) = PrepareRestore(repository, manifest, requestedBranch, requestedPath, remote);
        var config = new ConfigService().LoadConfigStrict(directory)?.Archive ?? new ArchiveConfig(); config.Validate();
        var allocation = Estimate(entry, manifest, false);
        CheckSpace(repository.Common, allocation, config);
        if (path != null) CheckSpace(Path.GetDirectoryName(path)!, allocation, config);
        Verify(repository, entry, manifest);
        dependencies.Checkpoint("before-restore");
        _ = store.Load(id);
        if (manifest.Worktree != null) SafeDeleteFiles.CheckGitInputs(directory, manifest);
        SafeDeleteHistory.Import(directory, entry, manifest);
        RestoreUndo.Guard(directory, output, undo =>
        {
            foreach (var tip in manifest.Tips.Where(tip => SafeDeleteGit.Ref(directory, tip.RecoveryRef(id)) == null))
                undo.CreateRef(tip.RecoveryRef(id), tip.Oid);
            if (branch != null) undo.CreateRef("refs/heads/" + branch, manifest.PrimaryOid);
            try { RestoreWorktree(undo, entry, manifest, branch, path); }
            catch (InvalidDataException ex) when (ChangedSettings(directory, manifest, storedOnly: false) is { Length: > 0 } changed)
            {
                throw new InvalidDataException($"{ex.Message}; shared Git settings changed since the archive: {changed}", ex);
            }
            if (remote)
            {
                CheckRemoteRestore(manifest);
                RemoteGit.Require(RemoteGit.Push(directory, isolated: true, "push", $"--force-with-lease=refs/heads/{manifest.Branch}:", "--", manifest.Remote!, $"{manifest.RemoteOid}:refs/heads/{manifest.Branch}"), $"git push {manifest.Remote} failed");
            }
        });
        output.WriteLine(WorktreeEntry.OneLine($"Restored primary {manifest.PrimaryOid} to {branch ?? "detached HEAD"}{(path == null ? "" : " at " + path)}; archive retained"));
        SafeDeleteStore.Describe(output, manifest);
    }

    private (string? Branch, string? Path) PrepareRestore(SafeDeleteRepository repository, SafeDeleteManifest manifest, string? requestedBranch, string? requestedPath, bool remote)
    {
        var branch = requestedBranch ?? manifest.Branch;
        var path = requestedPath == null ? manifest.Worktree : Path.GetFullPath(requestedPath, directory);
        var platform = "unsupported";
        if (OperatingSystem.IsWindows()) platform = "windows";
        else if (OperatingSystem.IsLinux()) platform = "linux";
        if (manifest.Worktree != null && manifest.Platform != platform)
            throw new InvalidDataException("Worktree metadata belongs to a different platform; native reconstruction required");
        if (manifest.Worktree != null)
        {
            SafeDeleteFiles.CheckGitInputs(directory, manifest);
            CheckSettings(directory, manifest);
        }
        if (branch != null)
        {
            SafeDeleteGit.BranchName(directory, branch);
            if (SafeDeleteGit.Ref(directory, "refs/heads/" + branch) != null)
                throw new InvalidDataException($"Restore branch collision: {branch} exists; name a new one with --branch <new-name>");
        }
        if (path != null) CheckRestorePath(repository, path);
        if (manifest.ObjectFormat != SafeDeleteGit.Require(directory, "rev-parse", "--show-object-format")) throw new InvalidDataException("Repository object format differs");
        foreach (var tip in manifest.Tips)
        {
            var existing = SafeDeleteGit.Ref(directory, tip.RecoveryRef(manifest.Id));
            if (existing != null && existing != tip.Oid) throw new InvalidDataException("Recovery ref collision");
        }
        if (remote) CheckRemoteRestore(manifest);
        return (branch, path);
    }

    internal static void CheckRestorePath(SafeDeleteRepository repository, string path)
    {
        SafeDeletePaths.NoLinks(path);
        if (PathContainment.Within(path, repository.Common)) throw new InvalidDataException("Restore path is inside Git administrative data");
        if (Directory.Exists(path) || File.Exists(path) || repository.ReadTrees().Any(t => PathContainment.Same(t.Path, path))) throw new InvalidDataException("Restore path collision");
    }

    private void RestoreWorktree(RestoreUndo undo, string entry, SafeDeleteManifest manifest, string? branch, string? path)
    {
        if (path != null)
        {
            undo.AddWorktree(path, branch ?? manifest.PrimaryOid, name => manifest.Files.FirstOrDefault(file => file.Path == name) switch
            {
                { Kind: "file" } => (SafeDeletePaths.Child(Path.Combine(entry, "files"), name), null),
                var other => (null, other?.LinkTarget),
            });
            dependencies.Checkpoint("before-reconstruct");
            if (manifest.Worktree != null)
            {
                Reconstruct(entry, path, manifest);
                CheckReconstruction(path, manifest);
            }
            else SafeDeleteGit.Require(path, "reset", "--hard", manifest.PrimaryOid);
        }
    }

    private void CheckRemoteRestore(SafeDeleteManifest manifest)
    {
        if (manifest.RemoteOid == null || manifest.Remote == null || manifest.Branch == null) throw new InvalidDataException("Archive has no original same-name remote tip");
        var url = SafeDeleteGit.Require(directory, "remote", "get-url", "--push", manifest.Remote);
        if (SafeDeleteGit.Redact(url) != manifest.RemoteUrl || SafeDeleteGit.Require(directory, "remote", "get-url", manifest.Remote) != url) throw new InvalidDataException("Remote identity changed");
        var result = RemoteGit.Require(RemoteGit.Ask(directory, isolated: true, "ls-remote", "--", manifest.Remote, "refs/heads/" + manifest.Branch), $"{manifest.Remote} did not answer");
        if (result.Length != 0) throw new InvalidDataException("Remote restore collision: original same-name ref exists");
    }
}
