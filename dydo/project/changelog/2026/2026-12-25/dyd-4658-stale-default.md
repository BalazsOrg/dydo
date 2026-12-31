---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4658 - dydo archive clean no longer trusts a copy of origin's default branch that is not fetched

## Summary

After `git remote set-branches origin topic`, the local copy of origin's default branch is no longer fetched. When origin then rewrote that branch and dropped a commit,
`dydo archive clean` still counted the old copy as holding it. It deleted the branch as merged, or removed a detached worktree, with no warning and no archive entry.

Now, when origin's fetch setting does not take its default branch, `archive clean` keeps every branch and its line says why. The commits of a detached worktree that nothing else holds are archived.
A repository whose setting takes the default branch, as every ordinary clone's does, is cleaned as before.

`dydo clean` in 3.6.0 loses the commit too.

## Files Changed

- `Services/MergedBranchJudge.cs` and `DynaDocs.Tests/Machine/Clean/CleanFetchTests.cs`
- `dydo/reference/dydo-commands-archive-clean.md` and its `Scaffold/` copy
