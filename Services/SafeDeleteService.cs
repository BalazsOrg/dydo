namespace DynaDocs.Services;

using DynaDocs.Models;
using DynaDocs.Utils;

/// <summary>
/// <c>dydo archive branch</c> and <c>worktree</c>: archive, prove, then delete. Listing and restoring are in
/// SafeDeleteService.Restore.cs, the proof and the space estimates in SafeDeleteService.Proof.cs.
/// </summary>
internal sealed partial class SafeDeleteService(string directory, SafeDeleteDependencies dependencies, TextWriter output)
{
    private SafeDeleteGitHubTarget? _gitHubTarget;
    private bool _started;

    internal int Archive(string kind, string target, string? requestedRemote, bool dryRun) => Execute(() =>
    {
        var repository = new SafeDeleteRepository(directory);
        if (kind == "worktree" && T3Path(repository, Path.GetFullPath(target, directory)) is { } t3)
        {
            T3Worktrees.Answer(output, [t3]);
            return;
        }
        var store = new SafeDeleteStore(repository.Root, output);
        var uncommitted = ArchiveCleanup.Open(repository, directory, dependencies);
        var (manifest, tree, config) = Prepare(repository, kind, target, requestedRemote, dryRun);
        var cwd = tree?.Path ?? directory;
        var branch = manifest.Branch;
        var remote = manifest.Remote;
        var remoteOid = manifest.RemoteOid;
        var estimates = Estimate(cwd, manifest);
        CheckSpace(repository.Common, estimates, config);
        if (dryRun)
        {
            var unknown = remoteOid != null && !SafeDeleteGit.Read(directory, "cat-file", "-e", remoteOid).Ok;
            output.WriteLine($"Dry run: archiveBytes={estimates.Archive}; proofScratchBytes={estimates.Scratch}; sumBytes={checked(estimates.Archive + estimates.Scratch)}; remote objects={(unknown ? "unknown; lower-bound estimate (no fetch)" : "present or absent")}; remote transfer size is not promised before transfer");
            output.WriteLine(WorktreeEntry.OneLine($"Would archive {target}, then delete remote={remote ?? "none"}, worktree={tree?.Path ?? "none"}, localBranch={branch ?? "none"}; busy probe not run"));
            return;
        }
        using var held = store.Lock();
        _started = true;
        var fetchedRef = "refs/dydo-fetch/" + manifest.Id;
        try
        {
            if (remoteOid != null)
            {
                dependencies.Checkpoint("before-fetch");
                CheckSpace(repository.Common, Estimate(cwd, manifest), config);
                RemoteGit.Require(RemoteGit.Fetch(directory, isolated: true, "-c", "gc.auto=0", "-c", "maintenance.auto=false", "fetch", "--refmap=", "--no-tags", "--no-write-fetch-head", "--no-auto-maintenance", "--no-recurse-submodules", "--", remote!, $"refs/heads/{branch}:{fetchedRef}"), $"git fetch {remote} failed");
                if (SafeDeleteGit.Ref(directory, fetchedRef) != remoteOid) throw new InvalidDataException("Remote moved during fetch; retained");
                CheckSpace(repository.Common, Estimate(cwd, manifest), config);
            }
            WriteArchive(repository, store, manifest, tree);
        }
        finally
        {
            var fetched = SafeDeleteGit.Ref(directory, fetchedRef);
            if (fetched != null && fetched == remoteOid) SafeDeleteGit.Read(directory, "update-ref", "--no-deref", "-d", fetchedRef, remoteOid!);
            else if (fetched != null) output.WriteLine($"Temporary fetch ref {fetchedRef} changed; retained for inspection");
        }
        // Last, so a run that refuses has removed nothing from the archive.
        ArchiveCleanup.Run(store, uncommitted, manifest.Created.UtcDateTime, false, output);
    });

    private string? T3Path(SafeDeleteRepository repository, string path)
    {
        var tree = repository.TreeAt(path).Tree;
        return T3Worktrees.Owns(dependencies.T3, tree, path) ? tree?.Path ?? path : null;
    }

    private (SafeDeleteManifest Manifest, WorktreeEntry? Tree, ArchiveConfig Config) Prepare(SafeDeleteRepository repository, string kind, string target, string? requestedRemote, bool dryRun)
    {
        WorktreeEntry? tree = null;
        string? branch;
        if (kind == "worktree")
        {
            var path = Path.GetFullPath(target, directory);
            (tree, var refusal) = repository.TreeAt(path);
            if (tree == null) throw new InvalidDataException(refusal ?? "Target is not a registered linked worktree");
            branch = tree.Branch;
        }
        else { branch = target; SafeDeleteGit.BranchName(directory, branch); }
        var config = new ConfigService().LoadConfigStrict(directory)?.Archive ?? new ArchiveConfig();
        config.Validate();
        var remote = branch == null ? null : repository.SelectRemote(branch, requestedRemote);
        repository.Eligible(branch, tree, dependencies, dryRun, remote != null);
        if (branch != null && repository.DefaultElsewhere(branch, remote) is var (why, advice))
            throw new InvalidDataException(WorktreeEntry.OneLine($"Default branch is protected: {branch} stays, because {why}; {advice}"));
        var cwd = tree?.Path ?? directory;
        SafeDeleteRepository.SupportedState(cwd);
        var local = branch == null ? null : SafeDeleteGit.Ref(directory, "refs/heads/" + branch);
        var remoteOid = remote == null ? null : repository.RemoteOid(remote, branch!);
        if (local == null && remoteOid == null && tree == null) throw new InvalidDataException("Branch is absent locally and on the selected remote");
        var remoteUrl = EligibleRemote(remote, branch, remoteOid);
        var now = dependencies.Now().ToUniversalTime();
        var manifest = new SafeDeleteManifest
        {
            Id = now.ToString("yyyyMMddTHHmmssfffffffZ") + "-" + Guid.NewGuid().ToString("N"),
            Created = now, Expires = now.AddDays(30), Repository = repository.Common,
            ObjectFormat = SafeDeleteGit.Require(directory, "rev-parse", "--show-object-format"),
            Worktree = tree?.Path, Branch = branch, LocalOid = local, Remote = remote,
            RemoteUrl = remoteUrl == null ? null : SafeDeleteGit.Redact(remoteUrl), RemoteOid = remoteOid,
            GitHubRepositoryId = _gitHubTarget?.Metadata?.Id,
            PrimaryOid = tree?.Head ?? local ?? remoteOid!
        };
        CaptureWorktree(tree, cwd, manifest);
        ReportUpstream(branch);
        return (manifest, tree, config);
    }

    private static void CaptureWorktree(WorktreeEntry? tree, string cwd, SafeDeleteManifest manifest)
    {
        if (tree != null)
        {
            manifest.GitInputs = SafeDeleteFiles.CaptureGitInputs(cwd);
            manifest.Files = SafeDeleteFiles.Capture(tree.Path);
            SafeDeleteFiles.CaptureRoot(tree.Path, manifest);
            manifest.Status = SafeDeleteGit.Status(cwd);
            foreach (var key in CapturedSettings)
            {
                var value = SafeDeleteGit.Read(cwd, "config", "--get", key);
                if (value.Ok) manifest.GitConfig[key] = value.Text.Trim();
            }
        }
    }

    private string? EligibleRemote(string? remote, string? branch, string? oid)
    {
        _gitHubTarget = null;
        var remoteUrl = remote == null ? null : SafeDeleteGit.Require(directory, "remote", "get-url", "--push", remote);
        if (remote != null)
        {
            // QUIRK(Git): a remote may push to another server than it fetches from, or to several, and what one holds says nothing of the others.
            var fetchUrl = SafeDeleteGit.Require(directory, "remote", "get-url", remote);
            var pushUrls = SafeDeleteGit.Require(directory, "remote", "get-url", "--push", "--all", remote).Split('\n');
            if (fetchUrl != remoteUrl || pushUrls.Length != 1) throw new InvalidDataException("Different/multiple remote push URLs are unsupported");
            if (branch!.StartsWith("feature/", StringComparison.Ordinal)) throw new InvalidDataException("Remote feature/* branch is protected");
            _gitHubTarget = new SafeDeleteGitHubTarget(remoteUrl!, branch!, oid);
            var refusal = dependencies.CheckGitHub(_gitHubTarget);
            if (refusal != null) throw new InvalidDataException(refusal);
        }
        return remoteUrl;
    }

    private void WriteArchive(SafeDeleteRepository repository, SafeDeleteStore store, SafeDeleteManifest manifest, WorktreeEntry? tree)
    {
        var cwd = tree?.Path ?? directory;
        if (manifest.RemoteOid != null) manifest.Copies = SafeDeleteHistory.Copies(directory, manifest.Remote!, manifest.Branch!);
        SafeDeleteHistory.Capture(cwd, manifest);
        var entry = Path.Combine(repository.Root, ".incomplete-" + manifest.Id);
        SafeDeletePaths.NoLinks(entry);
        Directory.CreateDirectory(entry);
        store.Save(entry, manifest);
        dependencies.Checkpoint("before-copy");
        SafeDeleteHistory.Write(cwd, entry, manifest);
        if (tree != null)
        {
            SafeDeleteFiles.CopyGitInputs(cwd, entry, manifest, independent: false);
            SafeDeleteFiles.Copy(tree.Path, Path.Combine(entry, "files"), manifest.Files, false);
        }
        store.HashPayloads(entry, manifest);
        store.Save(entry, manifest);
        dependencies.Checkpoint("before-proof");
        Verify(repository, entry, manifest);
        Recheck(repository, manifest, tree, dependencies);
        manifest.Complete = true;
        store.Save(entry, manifest);
        var published = Path.Combine(repository.Root, manifest.Id);
        Directory.Move(entry, published);
        output.WriteLine($"Verified archive {manifest.Id}: {published}");
        Delete(repository, store, published, manifest, tree);
        SafeDeleteStore.Describe(output, manifest);
    }

    private void Delete(SafeDeleteRepository repository, SafeDeleteStore store, string entry, SafeDeleteManifest manifest, WorktreeEntry? tree)
    {
        try
        {
            dependencies.Checkpoint("before-delete");
            Recheck(repository, manifest, tree, dependencies);
            // Revalidate persisted bytes, not just the previously verified in-memory snapshot.
            _ = store.Load(manifest.Id);
            if (manifest.RemoteOid != null)
            {
                manifest.DeleteOutcome = "remote deletion pending; local target retained"; store.Save(entry, manifest);
                dependencies.Checkpoint("before-remote-delete");
                RecheckRemote(repository, manifest);
                Recheck(repository, manifest, tree, dependencies);
                if (!SafeDeleteHistory.Copies(directory, manifest.Remote!, manifest.Branch!).SequenceEqual(manifest.Copies))
                    throw new InvalidDataException("The copy of the remote branch changed; target retained");
                RemoteGit.Require(RemoteGit.Push(directory, isolated: true, "push", $"--force-with-lease=refs/heads/{manifest.Branch}:{manifest.RemoteOid}", "--", manifest.Remote!, $":refs/heads/{manifest.Branch}"), $"git push {manifest.Remote} failed");
                _gitHubTarget!.DeletedByInvocation = true;
                manifest.DeleteOutcome = "remote deleted; worktree/local branch retained"; store.Save(entry, manifest);
            }
            if (tree != null)
            {
                dependencies.Checkpoint("before-worktree-delete");
                RecheckRemote(repository, manifest);
                Recheck(repository, manifest, tree, dependencies);
                manifest.DeleteOutcome += "; worktree removal pending"; store.Save(entry, manifest);
                // No fallback recursive deletion: Git must successfully unregister exactly this worktree.
                LinkSafeDelete.OpenFolders(tree.Path);
                SafeDeleteGit.Require(directory, "worktree", "remove", "--force", "--", tree.Path);
                manifest.DeleteOutcome = "remote step complete; worktree removed; local branch retained"; store.Save(entry, manifest);
            }
            if (manifest.LocalOid != null)
            {
                dependencies.Checkpoint("before-local-delete");
                RecheckRemote(repository, manifest);
                new SafeDeleteRepository(directory).Eligible(manifest.Branch, null, dependencies, false, manifest.Remote != null);
                if (repository.ReadTrees().Any(t => t.Branch == manifest.Branch)) throw new InvalidDataException("Branch became checked out; retained");
                if (tree == null) Recheck(repository, manifest, null, dependencies);
                else CheckBranchReflog(repository.Directory, manifest);
                manifest.DeleteOutcome += "; local deletion pending"; store.Save(entry, manifest);
                if (LinkedWorktree.DeleteBranch(directory, manifest.Branch!, manifest.LocalOid) is { } kept) throw new InvalidDataException($"Local branch retained: {kept}");
            }
            manifest.DeleteOutcome = "complete: captured remote/worktree/local targets removed (absent components required no deletion)";
            store.Save(entry, manifest);
        }
        catch (Exception ex) when (ArchiveFailure.Expected(ex))
        {
            output.WriteLine($"Partial/refused deletion: {manifest.DeleteOutcome}; verified archive retained at {entry}");
            output.WriteLine($"Remaining local={SafeDeleteGit.Ref(directory, "refs/heads/" + manifest.Branch) ?? "absent"}; worktreeExists={tree != null && Directory.Exists(tree.Path)}; remote deletion uses the recorded lease and may require inspection after transport failure");
            throw new InvalidDataException(ex.Message, ex);
        }
    }

    private void RecheckRemote(SafeDeleteRepository repository, SafeDeleteManifest manifest)
    {
        if (_gitHubTarget == null) return;
        var remote = manifest.Remote!;
        var pushUrls = SafeDeleteGit.Require(directory, "remote", "get-url", "--push", "--all", remote).Split('\n');
        if (pushUrls.Length != 1 || pushUrls[0] != _gitHubTarget.Url || SafeDeleteGit.Require(directory, "remote", "get-url", remote) != _gitHubTarget.Url)
            throw new InvalidDataException("Remote identity changed");
        var expected = _gitHubTarget.DeletedByInvocation ? null : _gitHubTarget.Oid;
        if (repository.RemoteOid(remote, manifest.Branch!) != expected) throw new InvalidDataException("Remote ref changed/recreated; remaining local targets retained");
        var reason = dependencies.CheckGitHub(_gitHubTarget);
        if (reason != null) throw new InvalidDataException(reason);
        if (repository.RemoteOid(remote, manifest.Branch!) != expected) throw new InvalidDataException("Remote ref changed/recreated during eligibility check; remaining local targets retained");
    }

    private static void Recheck(SafeDeleteRepository repository, SafeDeleteManifest manifest, WorktreeEntry? tree, SafeDeleteDependencies dependencies)
    {
        var currentRepository = new SafeDeleteRepository(repository.Directory);
        if (!PathContainment.Same(currentRepository.Common, repository.Common)) throw new InvalidDataException("Repository identity changed");
        var current = tree == null ? null : currentRepository.Trees.SingleOrDefault(t => PathContainment.Same(t.Path, tree.Path));
        currentRepository.Eligible(manifest.Branch, current, dependencies, false, manifest.Remote != null);
        if (manifest.Branch != null && SafeDeleteGit.Ref(repository.Directory, "refs/heads/" + manifest.Branch) != manifest.LocalOid)
            throw new InvalidDataException("Local ref changed; target retained");
        SafeDeleteRepository.SupportedState(tree?.Path ?? repository.Directory);
        var history = new SafeDeleteManifest { Id = manifest.Id, LocalOid = manifest.LocalOid, RemoteOid = manifest.RemoteOid, Branch = manifest.Branch, Worktree = manifest.Worktree, Copies = manifest.Copies };
        SafeDeleteHistory.Capture(tree?.Path ?? repository.Directory, history);
        if (!history.Tips.SequenceEqual(manifest.Tips) || !history.GitMetadata.OrderBy(p => p.Key).SequenceEqual(manifest.GitMetadata.OrderBy(p => p.Key)))
            throw new InvalidDataException("Source reflog/per-worktree history changed; target retained");
        if (tree == null) return;
        if (current == null || current.Head != tree.Head || current.Branch != tree.Branch) throw new InvalidDataException("Registered worktree changed");
        SafeDeleteFiles.CheckGitInputs(tree.Path, manifest);
        if (!SafeDeleteFiles.RootMatches(tree.Path, manifest) || !SafeDeleteFiles.Capture(tree.Path).SequenceEqual(manifest.Files) || SafeDeleteGit.Status(tree.Path) != manifest.Status)
            throw new InvalidDataException("Source file/status snapshot changed; target retained");
        var index = SafeDeleteGit.Require(tree.Path, "rev-parse", "--path-format=absolute", "--git-path", "index");
        if (manifest.PayloadHashes.TryGetValue("index", out var hash) && SafeDeletePaths.Hash(index) != hash) throw new InvalidDataException("Source index changed");
    }

    private static void CheckBranchReflog(string directory, SafeDeleteManifest manifest)
    {
        var name = "logs/refs/heads/" + manifest.Branch;
        var path = SafeDeleteGit.Require(directory, "rev-parse", "--path-format=absolute", "--git-path", name);
        SafeDeletePaths.NoLinks(path);
        var current = File.Exists(path) ? Convert.ToBase64String(File.ReadAllBytes(path)) : null;
        manifest.GitMetadata.TryGetValue(name, out var captured);
        if (current != captured) throw new InvalidDataException("Source branch reflog changed; local branch retained");
    }

    private void ReportUpstream(string? branch)
    {
        if (branch == null) return;
        var upstream = SafeDeleteGit.Read(directory, "config", "--get", $"branch.{branch}.merge");
        if (upstream.Ok && upstream.Text.Trim() != "refs/heads/" + branch)
            output.WriteLine(WorktreeEntry.OneLine($"Differently named integration upstream {upstream.Text.Trim()} kept; only refs/heads/{branch} is targeted"));
    }

    private string Outcome(Exception ex)
    {
        if (_started) return "archives retained; inspect reported deletion progress before retrying";
        return ex.InnerException is ProbeStrandedException ? "nothing else was changed" : "nothing was changed";
    }

    private int Execute(Action action, string? advice = null)
    {
        GitRunner.ForgetTheCallersRepository();
        try { action(); return 0; }
        catch (Exception ex) when (ArchiveFailure.Expected(ex))
        {
            output.WriteLine($"archive: {ex.Message}; {advice ?? Outcome(ex)}");
            return 2;
        }
    }
}
