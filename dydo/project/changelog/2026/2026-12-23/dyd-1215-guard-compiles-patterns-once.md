---
area: project
type: changelog
date: 2026-12-23
---

# DYD-1215 - The guard compiles each nudge pattern once

## Summary

The guard compiled every command nudge's pattern twice on each allowed shell call, once for the blocks and
once for the warnings. It now compiles each nudge pattern once per process, new-file nudges included. A
pattern added to `dydo.json` while the process runs is compiled when it is first read. What the guard
allows, refuses and prints is unchanged.

## Files Changed

- `Commands/GuardCommand.Nudges.cs` and `Commands/GuardCommand.NewFileNudges.cs`
- `DynaDocs.Tests/Integration/GuardHook/GuardHookNudgeCompilationTests.cs`
- This entry
