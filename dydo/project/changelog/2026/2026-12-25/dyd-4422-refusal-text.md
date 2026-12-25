---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4422 - The guard no longer offers a command for the wrong folder

## Summary

The guard refuses `cd build && git clean -fdx` and told the agent to "just run" `git clean -fdx`. Run where the
agent stands, that cleans the whole project and deletes work git can't bring back. The refusal now names the folder,
says not to run the rest from the current one, and gives two ways that work: name the folder to the command itself,
or run the `cd` alone and check that it held. It prints no rewritten command.

The other refusals were checked for the same fault. The nudge that offers `dydo ...` in place of `npx dydo ...` now
says that what stands before it, such as a `cd`, still belongs to the command. Two hints of the PR check now say
where to run `git worktree prune`, and that naming the branch leaves the rest of the command as it was.

What the guard allows and refuses is unchanged.

## Files Changed

- `Commands/GuardCommand.Shell.cs`, `Commands/GuardCommand.Nudges.cs` and `Commands/GuardCommand.PrReady.cs`
- `DynaDocs.Tests/Integration/GuardHook/GuardHookRefusalTextTests.cs`
- This entry
