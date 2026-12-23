---
explains: ["Commands/ArchiveCommand.cs", "Commands/CleanCommand.cs", "Services/Archive*.cs", "Services/SafeDelete*.cs", "Services/Uncommitted*.cs", "Services/Worktree*.cs", "Services/RestoreUndo.cs", "Services/MergedBranchJudge.cs", "Services/SubmoduleWork.cs", "Services/NestedRepositories.cs", "Utils/PathContainment.cs", "Models/Uncommitted*.cs"]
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
worktrees in bulk, keeps their uncommitted work for 90 days, keeps unmerged branches and never touches a remote;
[its section](#dydo-archive-clean) has its rules. The rest of this section is about `branch` and `worktree`.

The selected upstream chooses only the remote. Only the local branch's **same-name** remote ref is
targeted; a differently named integration upstream is reported as kept. With no upstream, select
origin, the sole remote, or require `--remote` when ambiguous. Local repositories need no remote.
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
reflog/per-worktree metadata and payload hashes remain on this machine. Worktree entries additionally
contain every file (ignored and untracked included), empty directories, link/permission metadata,
the original index and a separate pack containing its referenced objects. No commit is made.
Partially staged and working versions remain distinct. The command imports into a fresh object
store without alternates or inherited Git environment, reconstructs files/index/status and verifies
the result before publishing a complete archive or deleting anything.
Saved Git file-mode, case, symlink and line-ending settings are installed in the independent proof
repository and, where enabled, the restored worktree's `config.worktree`. Verification uses Git
status without configuration overrides. Restore never changes shared or global Git settings; if
worktree configuration is disabled and inherited settings differ, restore refuses and names the setting that changed.

Deletion uses an expected-OID remote lease, then removes the worktree, then deletes its local branch
with compare-and-swap. Final snapshot/ref/activity rechecks detect concurrent changes. Busy probes
support Linux and Windows; Linux observes readable process working directories, while Windows
probes folder renaming. These checks leave a small race with arbitrary external writers. Unsupported
platforms refuse worktree removal. A stranded Windows probe locks the registration and reports its
recovery path. Failed later steps keep the verified archive, report what remains and exit 2; they
cannot promise rollback of an earlier remote deletion.

Main/current/locked/missing/in-use worktrees, checked-out branches and authoritative defaults are
protected. In-progress Git operations, shallow/partial/borrowed history, LFS/gitlink dependencies,
initialized nested repositories and unsupported file metadata refuse before deletion. Unix symbolic
links are recorded without traversal; special files, hard links, extended metadata and foreign
ownership refuse. Unsupported Windows reparse points, alternate streams, hard links and filesystem
metadata also refuse. Files retain Unix modes or Windows security descriptors. Worktree restoration
requires the original platform's metadata support.

T3 targets are recognized under default, configured and previous roots and the `/.t3/worktrees/`
path form. Unreadable T3 settings refuse worktree removal. Both `worktree` and `clean` leave a recognized
target in place and name what is left over in one line: the path, the branch or detached HEAD, and the reason. T3 documents no
supported way to release one chosen worktree while its thread and history stay (checked 23 December 2026).
T3's later automatic worktree recreation does not restore archived work.

Restore is local by default and never overwrites a branch, path or conflicting recovery ref.
The primary branch uses the original local tip (or remote-only tip); a worktree uses its saved HEAD
and stays detached unless `--branch` attaches it. Every captured tip is restored under
`refs/dydo-restored/<archive-id>/<tip-id>` and is listed with its bundle/ref mapping. Identical
existing recovery refs are accepted. `--branch` renames only the primary branch. Explicit `--remote`
republishes the original same-name remote tip, even when it diverged from the local tip, using a
create-only lease; an existing remote ref refuses. Archives remain after restoration and failures.
A refused restore leaves nothing behind: whatever it had created, a branch, recovery refs, a worktree or a folder, is removed again.

Retention is 30 calendar days for `branch` and `worktree` entries, with explicit UTC creation/expiry timestamps, and 90 days for
uncommitted-work entries. There is one cleanup: every actual `archive branch`, `archive worktree` or `archive clean` run removes
complete entries strictly past expiry, then the oldest uncommitted-work entries until those fit `clean.archiveSizeCapMb` in
`dydo.json` (default 1024). The cap never takes an entry younger than a day. The cleanup runs last: a `branch` or `worktree` run that
refuses has cleaned nothing, and a `clean` run cleans whatever became of its worktrees.
List, restore, help, dry-run, a refused `branch` or `worktree` run and inactivity never purge. `branch` and `worktree` entries have no size cap, and no background job exists.
One run holds the archive at a time; a second one changes nothing, says so and exits 2.
Malformed/incomplete entries are retained with diagnostics. Linked containers, corrupt/empty
payloads and traversal paths fail closed. Space requirements and defaults are documented in
[configuration](./configuration.md#fields).

The guard and generated Codex prefix rules admit archive/list/restore for ordinary agents and
subagents. Raw forced branch deletion, heads deletion through update-ref, push deletion/refspecs,
prune/mirror pushes and every direct worktree removal remain blocked. Nonforced `git branch -d`
remains compatible. These rules prevent accidents; they do not constrain a rogue process.

### dydo archive branch

Archive and delete the named local branch and its selected same-name remote ref.

- `--remote <remote>` selects a configured remote explicitly.
- `--dry-run` prints intent and archive/proof estimates without fetching, archiving or purging.

### dydo archive worktree

Archive every file and index version before removing one registered linked worktree and its branch.
The path must be the registered one. A path that differs from it only in letter case counts when the file system says both are one
directory; otherwise the run refuses and names both.

- `--remote <remote>` selects a configured remote for the attached branch.
- `--dry-run` prints intent and estimates without fetching or changing the target.

### dydo archive clean

Remove linked worktrees and archive only the work git does not already hold. Use it for the routine case, such as
the worktrees of merged work; use `dydo archive worktree` to keep every file and to delete the branch with it.

```bash
dydo archive clean --dry-run <worktree>...   # what would happen to the named worktrees; changes nothing
dydo archive clean <worktree>...             # remove the named worktrees, by path or branch name
dydo archive clean --all                     # remove every linked worktree it may remove
```

Name the worktrees, by path or branch, and run from outside them; naming none, or naming some with
`--all`, is a usage error with exit `2`. Run it with `--dry-run` first, look at what would
be archived, and commit anything worth keeping. `--all` also reaches other
sessions' worktrees, so confirm no session is live before using it. Each worktree
gets one line: removed, archived and removed (with the archive entry), skipped (with the reason) or
failed (with the reason), followed by whether its local branch was deleted or kept; a skipped or
failed worktree always keeps its branch, and its line says so.

- **Never touched:** the main checkout, the worktree holding the current directory, a T3 worktree, a locked
  worktree, one a running process is using, one that contains another registered worktree or the repository itself, one
  that contains a Git repository of its own holding work its remotes lack (uncommitted changes or commits), wherever that is, one in the middle of a Git operation (a merge, rebase or bisect, or a Git
  command holding a lock) and one with unresolved conflicts. Each is skipped with its reason. So is a worktree whose
  `dydo.json`, at HEAD or in the tree, cannot be parsed, dry run included: which evidence it holds is unknown.
- **Submodules:** the archive reads only the worktree itself, so a worktree with an initialized
  submodule that has staged, unstaged or untracked changes, or a commit on any local ref (HEAD, a
  branch, a tag, the stash) that none of its remote refs reach, is skipped with a reason naming the
  submodule: commit and push it, or clean it, first. A worktree whose
  submodules are clean and pushed is removed as usual.
- **What is archived:** the working and the staged version of every tracked file that differs from HEAD, byte for byte, edits
  hidden by `assume-unchanged` or `skip-worktree` included; untracked files; files ignored one by one, such as `.env`;
  dydo's ignored evidence under `<root>/agents/` for every dydo root (the one
  `dydo.json` names at HEAD, the one the worktree's `dydo.json` names, and `dydo`); and the commits nothing else holds: a detached
  HEAD, and commits only the worktree's own log, its `refs/worktree/`, or the log of a branch this run deletes names. A branch or a tag holds a commit; a remote-tracking ref of `origin` does
  only after this run has fetched. A link among those paths is never followed or copied: its
  path, whether it links a directory or a file, and its target are recorded.
- **What is not:** folders ignored as a whole, ignored links, and clones of repositories their remotes hold in full. The `WARNING:` names each as `NOT KEPT`; use `dydo archive worktree`
  when they matter. Build output, anything in a `bin`, `obj`, `node_modules` or `.vs` folder, in any case, is
  not archived and not named; under `<root>/agents/` the worktree's line counts it.
- **The warning:** a `WARNING:` on stderr, in a dry run too, lists everything archived and not kept, the entries this one will push
  out over the size cap, the archive path and the restore command. There is no confirmation step.
- **The entry:** `<git common dir>/dydo/safe-delete-archive/.uncommitted/<UTC timestamp>-<branch>/` with
  `tracked.patch` and `staged.patch` (HEAD to the working and to the staged version), `working/` (the changed tracked files as they were), `untracked/`,
  `evidence/`, `ignored/` and `manifest.json`
  (worktree, branch, HEAD, commits, files, sizes, hashes, time, links). The ref `refs/dydo-archive/<id>` keeps its commits from Git's garbage
  collection and goes with the entry.
- **Copy, prove, check again, remove:** the copy is written under a temporary name and proved from the bytes on disk:
  the patches must rebuild exactly the tracked work, every copied file must match its hash, and the changed files are rebuilt in a scratch folder
  the way `restore` does it and compared. Only then does it become an
  entry. The check compares the staged version and the bytes of each changed file; it does not ask
  Git whether a file changed. A worktree that would not come back this way is not removed. The worktree is read once more just before it is removed. If the copy fails, as on a full
  disk, or the worktree changed meanwhile, its line is `failed` and nothing is removed. A run stopped at any point leaves the
  worktree or a finished entry; an unfinished copy keeps its `.incomplete-` name and is listed. When `<git common dir>/dydo` or a folder of the archive in it is a link, dydo does
  not follow it: no work is archived (so those worktrees fail), nothing is pruned or listed, the run
  prints `archive not pruned` with the reason and exits `2`.
- **Branches:** after `git fetch --prune origin`, the local branch is deleted when its tip is
  reachable from `origin/<default>`, or when no changes are left to merge into it, as after a squash or
  rebase merge: `git merge-tree --write-tree origin/<default> <tip>` merges cleanly to exactly
  `origin/<default>`'s tree, so the branch holds nothing origin lacks. That merge runs in a scratch bare
  repository that borrows the real object store, in its object format (SHA-1 or SHA-256), and reads no repository, global or system config, no
  inherited `GIT_*` variable and no attributes, so no merge driver, builtin or configured, can resolve a change away, and even a dry run adds nothing
  to the repository. Otherwise the branch is kept and the line says why (not merged,
  no origin, fetch failed, or the squash check failed, as with a git older than 2.38). The default is the branch origin advertises now (`git ls-remote --symref origin HEAD`),
  so a stale local `origin/HEAD` never decides; only when origin cannot answer do the local
  `origin/HEAD`, then `origin/main` or `origin/master`, stand in. `git branch -d` runs first; it also
  wants the branch merged into the current checkout's HEAD, so when it refuses,
  `git update-ref -d refs/heads/<branch> <verified tip>` follows, which deletes the branch only while it
  still points at the tip found on origin: a branch that moved since is kept. Remote branches are never
  touched.
- **Removal:** every junction and symlink inside the tree is unlinked first, so nothing recursive can
  follow one out of the tree. Then `git worktree remove --force` (the archive already holds the
  work); when that fails, as with paths past 260 characters on Windows, dydo deletes the folder
  itself through the extended-length path and removes its registration. `--all` skips a worktree whose folder is missing. Naming it archives what Git's own record of it still
  has, its commits and its staged version, and drops its registration.
- **Busy worktrees:** on Windows a worktree counts as in use when its folder cannot be renamed (a
  process has its working directory or an open file inside); on Linux when a process's working
  directory is inside it. macOS has no detection, so stop processes there first. If the Windows
  rename cannot be moved back, even after retries, that worktree's line is `failed`, naming where the
  folder is and the `Move-Item` that puts it back; dydo locks the worktree so `git worktree prune`
  keeps it meanwhile (unlock it after the move), and the run goes on.
- **`--dry-run`** prints the same lines and the same archive warning with `would`, and changes
  nothing: no fetch (branches are judged against the last fetch), no archive, no removal, no prune,
  no index rewrite (dydo runs git with optional locks off, so reads do not refresh a stat cache),
  and no busy check, since the Windows check renames the folder; each line says the busy check was not
  run.

Exit `0` when nothing failed; exit `2` when a removal failed, when a named worktree was not
removed (unknown or never touched), or when another run holds the archive. With `--all`, skips
exit `0`.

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
is named with that commit; restore does not check submodules out.

### dydo clean

The former name of [dydo archive clean](#dydo-archive-clean). It takes the same arguments, does exactly what that command does, and
says on stderr where it went; `dydo clean --archive` is `dydo archive list`. Entries it archived before the move stay in
`<git common dir>/dydo/clean-archive/`: `dydo archive list` names them, `dydo archive restore` restores them and
the archive's one cleanup removes them after their 90 days. Any real run also adds a ref `refs/dydo-archive/<id>` for each whose commit is still there.
Nothing new is written in that folder. The changes of such an entry come back staged. Restore names, as `NOT RESTORED`, each file the entry lists as
changed but holds no change for.

## Related

- [CLI Commands Reference](./dydo-commands.md)
