---
area: project
type: changelog
date: 2026-12-26
---

# DYD-4847, DYD-4848 - dydo archive clean removes only this repository's own, unlocked worktree

## Summary

`dydo archive clean`, and `dydo clean` before it, went by the paths and locks it had read when it started. Two things could go wrong:

- After a worktree was moved by hand, whatever stood at its old path was deleted. A clone there went with its whole Git database, commits that existed
  nowhere else included, and the run said `removed` (DYD-4847).
- A worktree locked while the run was fetching or cleaning another one was deleted although Git refused. Its branch went too, and the registration stayed
  behind, broken (DYD-4848). Its uncommitted work was in the archive.

Now dydo notes which worktree stands at each path when the run begins, and looks again when it gets to one, before it archives and right before it removes.
A folder that is not that worktree, one that is locked and one that holds a new repository are skipped with the reason, exit `2` when named; folder, branch and
registration stay. A dry run says the same. When Git refuses the removal, dydo stops. When Git cannot finish it, the line is `failed` and the rest stays; only on
Windows, where Git stops at paths past 260 characters, dydo finishes it, and only for the same folder. The branch goes last, only while it points at the commit judged on origin
and no other worktree has it checked out.

A refused `dydo archive restore` takes back what it had made by the same rule: a worktree that holds a file it did not write, or a worktree or branch somebody has taken up meanwhile, stays, and the output names it.

Where Git reads another place than the folder, dydo no longer takes its word that nothing is there: a worktree or a repository inside it with `core.worktree`,
`core.bare` or `commondir` set that way stays, and variables such as `GIT_DIR`, which Git sets for its hooks, are dropped when an archive command starts.

Both reported faults are older than 4.0.0; 3.6.0 has them too. Do not run either command while something else writes into the same worktree: what is written in
the last moments can still go with it.

## Files Changed

- `Services/LinkedWorktree.cs` (new), `Services/WorktreeCleaner.cs`, `Services/WorktreeWork.cs`, `Services/SafeDeleteRepository.cs`, `Services/RestoreUndo.cs`,
  `Services/SafeDeleteService.cs`, `Services/SafeDeleteService.Restore.cs`, `Services/UncommittedRestore.cs`, `Services/SafeDeleteWindowsMetadata.cs`, `Services/ArchivePlan.cs`,
  `Services/NestedRepositories.cs`, `Services/InnerRepository.cs`, `Services/GitRunner.cs`, `Utils/PathContainment.cs`
- `DynaDocs.Tests/Machine/Clean/`: `CleanIdentityTests.cs`, `CleanRemovalTests.cs` and `RestoreIdentityTests.cs` (new), `CleanCase.cs`, `CleanBranchTests.cs`, `CleanInnerRepositoryTests.cs`; `DynaDocs.Tests/coverage/dotnet-platforms.json`
- `dydo/reference/dydo-commands-archive-clean.md` and `dydo/reference/dydo-commands-worktrees.md` with their `Scaffold/` copies, and this entry
