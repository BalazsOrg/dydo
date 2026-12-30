---
area: project
type: changelog
date: 2026-12-29
---

# DYD-5195, DYD-5196, DYD-5197 - dydo archive clean goes by a file's bytes, not by Git's word that nothing changed

## Summary

`dydo archive clean` asked Git what had changed and deleted the rest without a word. Three kinds of work were in that rest:

- an edited tracked file outside a sparse checkout (DYD-5195)
- what a clean filter leaves out of a file, such as the outputs of a notebook under nbstripout (DYD-5196)
- the changes a paused `git rebase --autostash` or a stopped `git am` holds in a submodule or clone inside the worktree (DYD-5197)

Now a tracked file goes without a copy only when Git would write the same bytes again, other line endings aside. Every other one is archived with its own
bytes, named in the warning and restored with them. Git's status can't tell this: once the code of a notebook is committed, it calls the file unchanged, and
`git worktree remove` would delete the outputs too. A file under Git LFS is compared with the hash Git stores, so nothing is downloaded.

A submodule or clone inside keeps the worktree when a file in it has such a part, when a Git operation in it is unfinished, and when it is a locked worktree
of another repository (DYD-5201).

## Files Changed

- `Services/UnstoredBytes.cs` (new), `Services/UncommittedSnapshot.cs`, `Services/UncommittedArchive.cs`, `Services/InnerRepository.cs`
- `DynaDocs.Tests/Machine/Clean/CleanUnseenWorkTests.cs` (new)
- `dydo/reference/dydo-commands-archive-clean.md` with its `Scaffold/` copy, and this entry
