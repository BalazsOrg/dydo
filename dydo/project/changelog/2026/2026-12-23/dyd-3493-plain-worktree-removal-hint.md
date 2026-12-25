---
area: project
type: changelog
date: 2026-12-23
---

# DYD-3493 - Plain git worktree remove gets the right hint

## Summary

The guard refuses every `git worktree remove`. The plain form was refused with the hint for deleted branches; it now
gets the same text as the forced forms, the one [the guard's shell rules](../../../../understand/guard-system-bash.md)
promise: run `dydo archive worktree <path>` from outside the tree, `--dry-run` first. Only the text changed. What the guard
allows and refuses is the same.

The text naming a `dydo worktree cleanup` command, which never existed, was already gone (DYD-1261): the guard keeps those words
only to recognise and drop them from an older project's `dydo.json`. A test now holds that.

## Upgrade steps

None.

## Files Changed

- `Services/BashCommandAnalyzer.WorktreeRemoval.cs` and `Commands/GuardCommand.Shell.cs`
- `DynaDocs.Tests/Integration/GuardRoutes/GuardRoutesWorktreeRemovalTests.cs`
