---
area: project
type: changelog
date: 2026-12-23
---

# DYD-1215 - The guard compiles each warning pattern once

## Summary

The guard compiled every nudge pattern twice on each allowed shell call, once for the blocks and once for
the warnings. It now compiles each pattern once per process. A pattern added to `dydo.json` while the
process runs is compiled when it is first read. What the guard allows, refuses and prints is unchanged.

## Files Changed

- `Commands/GuardCommand.Nudges.cs` and `Commands/GuardCommand.NewFileNudges.cs`
- `DynaDocs.Tests/Integration/GuardHook/GuardHookNudgeCompilationTests.cs`
- This entry
