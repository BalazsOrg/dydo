---
explains: ["Commands/ArchiveCommand.cs", "Services/Archive*.cs", "Services/SafeDelete*.cs", "Services/UncommittedRestore.cs", "Services/Worktree*.cs", "Services/T3*.cs", "Services/RestoreUndo.cs", "Services/RemoteGit.cs", "Services/LinkSafeDelete.cs", "Utils/PathContainment.cs", "Models/Uncommitted*.cs"]
area: reference
type: reference
---

# CLI Commands: Archive and Clean

[CLI Commands Reference](./dydo-commands.md)

## Worktree Commands

### dydo archive

The one command for removing branches and worktrees safely: it archives first, and there is one archive with one list, one
restore and one cleanup.

```bash
dydo archive branch <name> [--remote <remote>] [--dry-run]
dydo archive worktree <path> [--remote <remote>] [--dry-run]
dydo archive clean <worktree>... | --all [--dry-run]
dydo archive list
dydo archive restore <id> [--branch <new-name>] [--path <new-path>] [--remote]
```

`branch` and `worktree` keep everything for 30 days and delete the branch too, locally and on the remote. `clean` removes
worktrees in bulk, keeps their uncommitted work for 90 days, keeps unmerged branches and never changes a remote.
Even `clean --dry-run` can contact `origin` to ask which branch is its default.
It names ignored files and folders it leaves out of clones and submodules. An unpushed annotated tag or local Git LFS
objects that would go with one of those repositories keep the worktree. When `clean` keeps the worktree's branch,
it leaves commits named in that branch's reflog to Git. To keep an earlier version of an amended commit, give it a branch
or tag before the reflog expires. See [the rules for clean](./dydo-commands-archive-clean.md).
The rest of this section is about `branch` and `worktree`.

The selected upstream chooses only the remote. Only the local branch's **same-name** remote ref is
targeted; a differently named integration upstream is reported as kept. With no upstream, select
origin, the sole remote, or require `--remote` when ambiguous. Local repositories need no remote.
With a remote, **`branch` and `worktree` require github.com** for an attached branch, even one you have never pushed.
A local path, GitLab, Gitea, Bitbucket or a GitHub Enterprise Server on another host will be refused.
You can still use `dydo archive clean` for worktrees. It leaves unmerged branches for you to handle.
The remote's live default, `feature/*` branches and open PR heads/bases are protected. The accepted
`gh` dependency must establish complete PR eligibility; offline, failed or unsupported lookups retain
the local target. Public GitHub repositories use the exact remote ref's complete open-PR head
associations, including heads used in upstream and other forks, plus the selected repository's
complete open-PR head/base associations. Private repositories are eligible only under closed-world
authority: the caller's token must read `fork=false`, `forks_count=0` and consistent private
visibility/identity. Internal visibility, private forks or private repositories with forks,
and incomplete/error responses refuse. An initially absent same-name remote ref is eligible only
in a public or private closed-world repository (`fork=false`, `forks_count=0`), read with the
caller's token. Complete own-repository open-PR head/base listings must prove no PR uses the name,
even when its head ref was deleted. The command performs no push and archives/cleans up locally;
all other unproved initial absence refuses. Search indexing supplies no authority.
Queries are bounded to 30 seconds, 8 MiB of response data and 100 pages per connection;
exhaustion refuses. Identity, visibility/fork metadata, OID and PR eligibility are rechecked before
each destructive step; metadata is also reread after pagination immediately before the leased push.

After this invocation's successful expected-OID leased deletion, its internal receipt carries the
verified pre-push head check into the remaining worktree/local steps. Initially absent refs require
closed-world authority at every check. Both routes reread repository metadata, exact ref absence
and complete current own-repository
head/base associations. A recreated remote ref (even at the old OID), changed metadata or lookup
failure stops the remaining deletions and retains the complete archive. The command never deletes
that recreated ref. A PR can still open between the final API read and push without moving the OID;
the lease does not make PR state and Git deletion atomic. Remote history is fetched
into a temporary ref before an eligible real archive. Dry-run
fetches nothing and labels missing remote-object estimates unknown/lower-bound.

Entries live in `<absolute git common dir>/dydo/safe-delete-archive/<id>/`, shared by linked
worktrees. A versioned manifest, nonempty self-contained history bundle, all captured tip IDs/OIDs,
reflog/per-worktree metadata and payload hashes remain on this machine. When the remote branch goes, git
deletes the copy of it here too, so what that copy and its log name is captured as well. Worktree entries additionally
contain every file (ignored and untracked included), empty directories, link/permission metadata,
the original index and a separate pack containing its referenced objects. No commit is made.
Partially staged and working versions remain distinct. The command imports into a fresh object
store without alternates or inherited Git environment, reconstructs files/index/status and verifies
the result before publishing a complete archive or deleting anything.
Saved Git file-mode, case, symlink and line-ending settings are installed in the independent proof
repository and, where enabled, the restored worktree's `config.worktree`. Verification uses Git
status without configuration overrides. Restore never changes shared or global Git settings; if
worktree configuration is disabled and inherited settings differ, restore refuses and names the setting that changed.
Restoring a `worktree` entry also requires the same shared Git `info/exclude` and `info/attributes` files.
Compare the file named in the refusal with its saved copy under `<entry>/git-inputs/`. A file absent at archive
time has no copy. A change to your global Git ignore rules can also change the reconstructed status.
Save your current rules before putting the old ones back to retry. You can copy individual files from `<entry>/files/`.

Deletion uses an expected-OID remote lease, then removes the worktree, then deletes its local branch
with compare-and-swap. Final snapshot/ref/activity rechecks detect concurrent changes. Busy probes
support Linux and Windows; Linux observes readable process working directories, while Windows
probes folder renaming. These checks leave a small race with arbitrary external writers. Unsupported
platforms refuse worktree removal. A stranded Windows probe locks the registration and reports its
recovery path. Failed later steps keep the verified archive, report what remains and exit 2; they
cannot promise rollback of an earlier remote deletion.

Main/current/locked/missing/in-use worktrees, checked-out branches and the default branch are
protected. The repository's own `init.defaultBranch`, a bare repository's HEAD and its remotes' HEADs as last fetched each name a default. When none of them does, the user's
`init.defaultBranch`, `main` and `master` are all protected. Besides, every remote is asked which branch is its default now, whichever one the run goes to, and
that branch is protected. A remote that does not answer protects what it was known to have: the branch when it had it at the last fetch, and every branch when its default was never known here
(`refs/remotes/<remote>/HEAD` is unset, as before the first fetch or after a fetch of single branches) or its fetch setting takes only some. A default it has changed to since then is not known. Where the fetch setting
takes every branch and the default has a copy here, `git remote set-head <remote> <branch>` names that default without asking the remote; a Git older than 2.48 never sets that ref on a fetch. One that names no default protects the branch when it
had it and the repository's own `init.defaultBranch` does not settle it. When nothing at all tells, `branch` and `worktree` refuse every branch.
Each refusal says what names the branch and how to change that.

No call to a remote asks anything at the terminal: Git's prompt is off, and OpenSSH runs with `BatchMode=yes` added to your own ssh command, so load a key that has a passphrase into an agent first.
An askpass program or credential helper of yours can still ask, until the limit ends the call.
A command of your own that is not named `ssh` runs as it is, unless `ssh.variant` is `ssh`. A question to a remote ends after 30 seconds and a fetch after 10 minutes. What it was to
check then stays, with that reason. A push has no limit, since one stopped half way would leave open what the remote did.

In-progress Git operations, shallow/partial/borrowed history, LFS/gitlink dependencies,
initialized nested repositories and unsupported file metadata refuse before deletion. Unix symbolic
links are recorded without traversal; special files, hard links, extended metadata and foreign
ownership refuse. SELinux's label is no such metadata: it is not recorded, and the system labels a restored file by its own policy. Unsupported Windows reparse points, alternate streams, hard links and filesystem
metadata also refuse. Files retain Unix modes or Windows security descriptors. Worktree restoration
requires the original platform's metadata support.

A T3 worktree is T3's to remove. It is recognized by the `/.t3/worktrees/` path form and under T3's default, configured and
previous roots. `worktree` and `clean` change nothing there, answer that T3 cleans it up by itself, and exit `0`, whatever state it is in and
with `--dry-run` too. So the output, not the exit code, says whether anything was archived. While T3's settings cannot be
read, a worktree outside a `/.t3/worktrees/` folder is refused, since it may be T3's. `branch` refuses a branch that a T3 worktree has
checked out, exits `2` and says the same: leave that branch until T3 has removed the worktree.

T3 does this only while its own cleanup is on: T3 **Settings → Worktrees → Cleanup**, which T3 ships switched off. By default that cleanup (T3 0.1.17) keeps the
branch and a worktree with uncommitted changes, and deletes ignored files without a copy. It never removes a folder that no T3 thread uses.

Restore is local by default and never overwrites a branch, path or conflicting recovery ref.
The primary branch uses the original local tip (or remote-only tip). A worktree comes back at its saved HEAD,
on its saved branch if it had one. An originally detached worktree stays detached unless `--branch` attaches it.
If the branch of a `worktree` entry already exists, use `--branch <new-name>` even when its tip is unchanged.
Every captured tip is restored under
`refs/dydo-restored/<archive-id>/<tip-id>` and is listed with its bundle/ref mapping. Identical
existing recovery refs are accepted. `--branch` renames only the primary branch. Explicit `--remote`
republishes the original same-name remote tip, even when it diverged from the local tip, using a
create-only lease; an existing remote ref refuses. Archives remain after restoration and failures.
A refused restore leaves nothing behind: whatever it had created, a branch, recovery refs, a worktree or a folder, is removed again.
A worktree that somebody locked or replaced meanwhile stays, with its branch, and so does one that holds a file the restore did not write, or a branch another worktree has checked out by then; the output names each.
Do not let anything else write into the worktree while it is being restored: what is written there can be lost, even when the restore succeeds.

Retention is 30 calendar days for `branch` and `worktree` entries, with explicit UTC creation and expiry timestamps.
Cleanup removes complete entries of those kinds strictly past expiry and retains unreadable or incomplete ones with diagnostics.
For uncommitted work, cleanup uses the UTC timestamp in the folder name, including in the former `clean-archive` folder.
**After 90 days even a damaged dated entry can be deleted.** Copy out anything you can recover before running cleanup.
Separate `.incomplete-*` folders stay.

Uncommitted-work entries together hold at most `clean.archiveSizeCapMb` of `dydo.json` (default 1024):
work that would pass it is not taken, and its worktree stays. The cleanup runs last: a `branch` or `worktree` run that
refuses has cleaned nothing, and a `clean` run cleans whatever became of its worktrees.
List, restore, help, dry-run, a refused `branch` or `worktree` run, a run that meets only T3 worktrees and inactivity never purge. `branch` and `worktree` entries have no size cap, and no background job exists.
One run holds the archive at a time; a second one changes nothing, says so and exits 2.
For `branch` and `worktree` entries, linked containers, corrupt/empty
payloads and traversal paths fail closed. Space requirements and defaults are documented in
[configuration](./configuration.md#fields).

The guard admits these commands and refuses raw deletion: see
[Archive-before-delete guard](../understand/guard-system-enforcement.md#archive-before-delete-guard).

### dydo archive branch

Archive and delete the named local branch and its selected same-name remote ref.

- `--remote <remote>` selects a configured remote explicitly.
- `--dry-run` prints intent and archive/proof estimates without fetching, archiving or purging.

### dydo archive worktree

Archive every file and index version before removing one registered linked worktree. The archive lasts 30 days.
For an attached branch this also deletes the local branch and its same-name remote branch, even without `--remote`.
Requires Linux or Windows. With an attached branch, the selected remote, if any, must be on github.com.
The path must be the registered one. A path that differs from it only in letter case counts when the file system says both are one
directory; otherwise the run refuses and names both.

- `--remote <remote>` selects a configured remote for the attached branch.
- `--dry-run` prints intent and estimates without fetching or changing the target.

### dydo archive list

List every archive entry: its identity, expiry and what it holds, with completeness, deletion progress and recoverable tips for `branch` and `worktree`
entries. An entry that cannot be read is named, the rest are still listed, and the exit code is 2. Listing never purges entries.

### dydo archive restore

Restore any listed entry locally without overwriting existing refs or directories.

- `--branch <new-name>` renames only the primary branch, or attaches an archived detached HEAD.
- `--path <new-path>` reconstructs into a new worktree location.
- `--remote` explicitly recreates only the absent original same-name remote ref with a create-only lease.

An uncommitted-work entry comes back as a worktree at its HEAD with the working files, the staged version, the untracked files, the evidence
and the links, its other commits under `refs/dydo-restored/<id>/`, on its own branch: recreated when it is gone, checked out as it is when it still points at that commit, and refused, asking for
`--branch <new-name>`, when it has moved on or is checked out elsewhere. Such an entry holds no remote branch, so `--remote` refuses. If its commit is no longer in the
repository, the restore refuses. A refusal names the entry's folder, where the files are. A submodule that stood at another commit than the staged one
is named with that commit; restore does not check submodules out. When a Git filter cannot run, the restore goes on and says so.

## Related

- [CLI Commands Reference](./dydo-commands.md)
- [Archive clean](./dydo-commands-archive-clean.md)
