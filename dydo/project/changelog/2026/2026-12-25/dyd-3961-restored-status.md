---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3961 - After dydo archive restore, git status lists every file the entry holds as changed

## Summary

An untracked `.gitattributes` came back after Git had recorded the other files as unchanged. So a file that only the attribute changes, such as one with CRLF line endings
under `*.txt text`, could be missing from `git status` and from the next `git add -A`. Restore now lets Git look once every file is there. The files themselves always came back whole.

## Files Changed

- `Services/UncommittedRebuild.cs` and `DynaDocs.Tests/Integration/Archive/ArchiveRestoredStatusTests.cs`
