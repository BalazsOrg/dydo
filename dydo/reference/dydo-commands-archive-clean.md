---
explains: ["Commands/CleanCommand.cs", "Services/WorktreeCleaner.cs", "Services/LinkedWorktree.cs", "Services/WorktreeWork.cs", "Services/CommitHolders.cs", "Services/RefLog.cs", "Services/ArchivePlan.cs", "Services/BuildOutput.cs", "Services/CleanWarning.cs", "Services/ArchiveCleanup.cs", "Services/Uncommitted*.cs", "Services/UnstoredBytes.cs", "Services/MergedBranchJudge.cs", "Services/AutomaticMerge.cs", "Services/InnerRepository.cs", "Services/NestedRepositories.cs", "Services/LinkSafeDelete.cs", "Services/RemoteGit.cs"]
area: reference
type: reference
---

# CLI Commands: Archive Clean

[CLI Commands Reference](./dydo-commands.md)

## Archive Clean Commands

### dydo archive clean

Remove linked worktrees and archive only the work Git does not already hold. To keep extra files, copy them out first.
The separate [dydo archive worktree](./dydo-commands-worktrees.md#dydo-archive-worktree) command keeps an archive for 30 days
and can delete both the local and same-name remote branch. It requires Linux or Windows. For an attached branch, the selected
remote, if any, must be on github.com. A local path counts as a remote.

```bash
dydo archive clean --dry-run <worktree>...   # what would happen; changes nothing
dydo archive clean <worktree>...             # remove the named worktrees, by path or branch name
dydo archive clean --all                     # every linked worktree it may remove
```

Run it from outside the worktrees, with `--dry-run` first. Even a dry run can ask `origin` which branch is its default.
Naming none, or naming some with
`--all`, is a usage error with exit `2`. `--all` also reaches other
sessions' worktrees, so first confirm no session is live. Each worktree
gets one line: removed, archived and removed (with the archive entry), skipped (with the reason) or
failed (with the reason), followed by whether its local branch was deleted or kept; a skipped or
failed worktree always keeps its branch, and its line says so.

- **Never touched:** the main checkout, the worktree holding the current directory, a locked
  worktree, one a running process is using, one that contains another registered worktree or the repository itself, one
  with a submodule or clone that holds work (next item), one in the middle of a Git operation (a merge, also of notes, rebase or bisect, or a Git
  command holding a lock) and one with unresolved conflicts. Each is skipped with its reason. So is a worktree whose
  `dydo.json`, at HEAD or in the tree, cannot be parsed, dry run included: which evidence it holds is unknown.
- **No longer this repository's worktree:** when a worktree was moved by hand, something else can have taken its path: a clone, a plain folder, a link, another
  repository's worktree or another one of this repository. It is skipped, dry run included, and the folder, the branch and the registration stay. If you moved the worktree, tell Git where it is with
  `git worktree repair <its new path>`, then clean it there.
  So is a worktree where Git is set to read another folder or repository (`core.worktree`, `commondir`), since Git then lists none of what is there.
- **While it runs:** what happened during the fetch or during another worktree's turn counts. Whether it is still the same, unlocked worktree with no other worktree inside is read again before its work is archived, after
  that, and right before it is removed. Git operations, conflicts and the repositories inside are looked at when its turn begins and again once its work is archived. So a skipped worktree can leave an
  entry behind, and its line names it. Whether a process uses the worktree is checked once, when its turn begins. One that was put in its place since the run began stays, even under the same name.
  These checks don't make it safe beside a writer: do not clean a worktree while something else is writing into it or into a repository inside it, since what is written in the last moments can go with it.
- **T3 worktrees:** left to T3, with an answer that says so in place of the line above; `--all` gives only their number. See
  [dydo archive](./dydo-commands-worktrees.md#dydo-archive).
- **Submodules and clones:** the archive reads only the worktree itself, so a Git repository inside keeps the worktree when it holds
  work its remotes lack, and the reason names it. That goes for submodules, untracked and ignored clones, even in build output or in place of a tracked file, a repository
  begun in a tracked folder, and every one of these inside another. Work is a staged, unstaged, hidden or
  untracked change, or a commit that a HEAD or any ref names, except `refs/remotes/` and `refs/prefetch/`, which only copy what a remote held.
  It is also a commit in a submodule that is not checked out now: Git keeps those in its own record of the worktree.
  So is what a paused rebase, a stopped `git am` or another unfinished Git operation in one holds, and the part of a committed file that a filter leaves out.
  So is a linked worktree that such a repository has outside this one, which would lose its repository. A locked worktree of another repository keeps the worktree too.
  Files in the folder of a submodule that is not set up keep the worktree too, and so does anything named `.git` that is no repository; Git lists none of what is in them.
  The same goes for a repository inside that is set to read its files from another place (`core.worktree`, `core.bare`, `commondir`).
  Cleanup leaves the worktree in place if a folder cannot be opened or a path it needs to check isn't valid UTF-8.
  An ordinary, unchanged tracked file can keep its old name. A folder, a change, a filter or a hidden edit can require
  you to give the path a UTF-8 name first.
- **Annotated tags and Git LFS:** a pushed commit alone does not save the message on a tag or the contents of a Git LFS file.
  A real run keeps the worktree if no outside remote advertises the annotated tag object itself. A dry run checks commits against
  remote-tracking refs and can say `would remove` where a real run will stop for a tag.
  Both runs keep the worktree when removing a clone or submodule would delete local Git LFS objects, even if you have uploaded them.
  dydo cannot verify the upload. It checks the default store and `lfs.storage` without requiring Git LFS.
  If the only copy is the checked-out file, the worktree stays too. Save it first. To keep the objects, move the LFS
  `objects` folder into a new directory outside the worktree and its Git record. In the clone or submodule, set
  `git config lfs.storage <absolute-path-to-that-directory>`. The store must hold the object for each checked-out file.
- **Asking the remotes:** a real run asks the remotes of each repository inside what their branches and tags reach, which takes a connection to them;
  one that does not answer [in time](./dydo-commands-worktrees.md#dydo-archive) keeps the worktree. A remote that is itself inside the worktree does not count. The repository's own refs stay as they are. A dry run goes by the remote-tracking refs.
- **What is archived:** the working and the staged version of every tracked file that differs from HEAD, byte for byte, edits
  hidden by `assume-unchanged` or `skip-worktree` and files outside a sparse checkout included; every other tracked file with bytes that Git would not write again,
  as when a clean filter leaves the outputs of a notebook out, also when `git status` calls it unchanged (other line endings alone do not count); untracked files; files ignored one by one, such as `.env`, in every folder;
  dydo's ignored evidence under `<root>/agents/` for every dydo root (the one
  `dydo.json` names at HEAD, the one the worktree's `dydo.json` names, and `dydo`); and the commits nothing else will hold.
  Those are the commits that the worktree's HEAD, its `refs/worktree/` and their logs name, and a branch this run deletes with its log, unless a branch the run leaves, a tag
  or origin's default branch reaches them when the whole run is over. So is the commit `ORIG_HEAD` names there.
  **If the worktree's branch stays, commits named in its reflog are left to Git**, even when HEAD's log also names them.
  After an amend, for example, the old commit may disappear when that reflog expires. Find it with `git reflog show <branch>`
  and give it a branch or tag of its own if you need it.
  The copy of any other branch of `origin` holds nothing, because it goes once origin drops the branch, as after a merged pull request.
  So a squash-merged branch comes back with every commit. A link among those paths is never followed or copied: its
  path, whether it links a directory or a file, and its target are recorded.
- **What is not:** folders ignored as a whole, even when one has replaced a tracked file, ignored links, clean clones whose work is on their remotes,
  and whatever a clone or submodule ignores, its `.env` included. The warning names the ignored files and folders inside the clone or submodule too.
  It also names commits that only the log of a submodule or clone inside names, and the description of a branch the run deletes.
  Copy out anything marked `NOT KEPT` that you need. Build output is not archived. The worktree's line names its own build folders,
  up to three and the number of the rest, and counts an agent's files in them. Build folders inside a clone or submodule are omitted
  from the warning. A folder is build output when it is named
  `bin`, `obj`, `node_modules` or `.vs`, in any case, Git ignores it as a folder, and nothing in it is tracked.
  A file or link with one of those names follows the usual rules for files and links.
  Nothing says that these go: empty folders, pipes and sockets, a file's times and extended attributes, a deleted branch's other settings, and the worktree's own Git settings (`config.worktree`, sparse checkout, what `git checkout --merge` needs).
- **Room:** the entries together may hold `clean.archiveSizeCapMb` (default 1024). A worktree whose work would pass that stays, and its line says how much it takes, what is large and how to go on; the rest of
  the run goes on. So does one whose work is larger than what the disk has free. No entry is ever removed to make room: it goes only when its 90 days are over. A worktree that has nothing but commits to archive always fits.
- **The warning:** a `WARNING:` on stderr, in a dry run too, lists the work to archive and the items marked `NOT KEPT` above.
  A dry run shows the proposed archive path and restore command. A real run prints them only after the copy succeeds.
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
- **The default branch stays:** the one origin names now, and every branch [dydo archive](./dydo-commands-worktrees.md#dydo-archive) protects as a possible
  default, as they were known before this run's fetch. While origin does not say which one that is, any branch that may be it stays. So does a branch another worktree has checked out.
- **Branches:** a real run first fetches the copies of origin's branches in `refs/remotes/origin/`, and nothing else, whatever
  `remote.origin.fetch`, `fetch.prune` or `fetch.pruneTags` say. It prunes nothing, since a copy can be the last thing that names a commit. In a repository that keeps no such copies, as a mirror, every branch is kept, and so it is
  when that setting does not take origin's default branch, since the copy of it may be out of date; that copy holds no commit then either. Then the local branch is deleted when its tip is
  reachable from `origin/<default>`, or when no changes are left to merge into it, as after a squash or
  rebase merge: `git merge-tree --write-tree origin/<default> <tip>` merges cleanly to exactly
  `origin/<default>`'s tree, so the branch changes nothing origin lacks. That merge runs in a scratch bare
  repository that borrows the real object store and reads no config, no
  inherited `GIT_*` variable and no attributes, so no merge driver can resolve a change away and nothing is added
  to the repository. Otherwise the branch is kept and the line says why (not merged,
  no origin, no answer, fetch failed, or the squash check failed, as with a git older than 2.38, or in a shallow clone
  with a git older than 2.40 or without the history the check needs). The default is the branch origin advertises now (`git ls-remote --symref origin HEAD`),
  so a stale local `origin/HEAD` never decides what counts as merged; only when origin cannot answer does the local
  `origin/HEAD` stand in, and without one every branch is kept. The branch goes last, once the worktree and its registration are gone, by `git update-ref -d refs/heads/<branch> <verified tip>`, which deletes it only while it
  still points at the tip found on origin, and only when no other worktree has it checked out; its settings in Git's config go with it. Remote branches are never
  touched. What is merged, and what still holds a commit, is read from the commits as they were written: `git replace` and
  `.git/info/grafts` change neither, nor do those of a submodule or clone inside. An entry's patches start from HEAD as the checkout showed it, though: when a
  `git replace` gave HEAD other files and is gone by the time of the restore, `dydo archive restore` refuses and names the entry's folder, which has the changed files. Set that
  replacement again to restore it.
- **Removal:** `git worktree remove --force` (the archive already holds the work). When Git refuses, as for a lock that came in
  that very moment, the line is `failed` with Git's reason, and folder, branch and registration stay. When Git dropped the registration but could not delete the whole
  folder, the line is `failed` too, and the rest and the branch stay. Only on Windows dydo then deletes the rest itself, since Git stops there at paths past 260 characters: through the extended-length path, and
  only while it is the same folder by its file ID. Nothing follows a link out of the
  tree; on Windows its junctions and symlinks are unlinked first, so there a late refusal can leave the folder without them. `--all` skips a worktree whose folder is missing. Naming it archives what Git's own record of it still
  has, its commits and its staged version, and drops its registration.
- **Busy worktrees:** on Windows a worktree counts as in use when its folder cannot be renamed (a
  process has its working directory or an open file inside); on Linux when a process's working
  directory is inside it. macOS has no detection, so stop processes there first. If the Windows
  rename cannot be moved back, even after retries, that worktree's line is `failed`, naming where the
  folder is and the `Move-Item` that puts it back; dydo locks the worktree so `git worktree prune`
  keeps it meanwhile (unlock it after the move), and the run goes on.
- **`--dry-run`** prints the same lines and the same archive warning with `would`, and changes
  nothing: no fetch (branches are judged against the last fetch; the remotes are only asked which branch is their default), no archive, no removal, no prune,
  no index rewrite (dydo runs git with optional locks off, so reads do not refresh a stat cache),
  and no busy check, since the Windows check renames the folder; each line says the busy check was not
  run.

Exit `0` when nothing failed; exit `2` when a removal failed, when a named worktree was not
removed (unknown or never touched), or when another run holds the archive. With `--all`, skips
exit `0`. A T3 worktree never makes the exit `2`.

### dydo clean

The former name of [dydo archive clean](#dydo-archive-clean). It takes the same arguments, does exactly what that command does, and
says on stderr where it went; `dydo clean --archive` is `dydo archive list`. Entries it archived before the move stay in
`<git common dir>/dydo/clean-archive/`: `dydo archive list` names them, `dydo archive restore` restores them and
the archive's one cleanup removes them after their 90 days. Any real run also adds a ref `refs/dydo-archive/<id>` for each whose commit is still there.
Nothing new is written in that folder. The changes of such an entry come back staged. Restore names, as `NOT RESTORED`, each file the entry lists as
changed but holds no change for.

## Related

- [CLI Commands Reference](./dydo-commands.md)
- [Archive](./dydo-commands-worktrees.md)
