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

Now dydo asks Git about each worktree when it gets to it, before it archives and right before it removes. A folder that is not that worktree, or one that is
locked, is skipped with the reason, exit `2` when it was named; folder, branch and registration stay. A dry run says the same. When Git refuses the removal,
dydo stops. It deletes a folder itself only when Git has dropped the registration and could not delete the rest. The branch goes last, and not while another
worktree has it checked out.

A refused `dydo archive restore` takes back the worktree it had made by the same rule: one that was locked or replaced meanwhile stays, with its branch.

Both faults are older than 4.0.0; 3.6.0 has them too.

## Files Changed

- `Services/LinkedWorktree.cs` (new), `Services/WorktreeCleaner.cs`, `Services/WorktreeWork.cs`, `Services/SafeDeleteRepository.cs`, `Services/RestoreUndo.cs`
- `DynaDocs.Tests/Machine/Clean/CleanIdentityTests.cs` (new)
- `dydo/reference/dydo-commands-archive-clean.md` and `dydo/reference/dydo-commands-worktrees.md` with their `Scaffold/` copies, and this entry
