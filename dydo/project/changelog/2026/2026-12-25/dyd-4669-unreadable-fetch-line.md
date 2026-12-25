---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4669 - dydo archive clean trusts only fetch settings it can read

## Summary

With a fetch setting that Git does not take, such as `++refs/heads/*:refs/remotes/origin/*`, `dydo archive clean` still took the copy of origin's default branch for current, and could delete a branch
whose commit origin had dropped. Only a setting that names both sides in full, the way Git reads them, counts now. With any other the branch stays, and a detached worktree's commits are archived.
A `^` line that matches no full name, such as `^gh-pages`, changes nothing, as in Git itself (DYD-4713).

## Files Changed

- `Services/MergedBranchJudge.cs` and `DynaDocs.Tests/Machine/Clean/CleanFetchTests.cs`
