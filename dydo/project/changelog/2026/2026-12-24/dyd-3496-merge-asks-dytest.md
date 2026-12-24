---
area: project
type: changelog
date: 2026-12-24
---

# DYD-3496 - dydo merge asks DYTEST

## Summary

`dydo merge` now asks DYTEST before a change to covered source lands, on a feature branch and on the default
branch. Covered source is what `gate.sources` in the project's `dytest.profile.json` lists. For such a PR it needs a
green for the tree that lands, made in the folder it runs in. A red, a missing green, an error or a DYTEST that is
not installed each stop the merge with the reason and the steps to run.

Every other PR merges as before, and a note says that DYTEST does not cover it. A project without a profile needs no
DYTEST. A PR cannot change a listed file and take it off the list at once, nor move it off.

dydo now starts `git`, `gh` and `dytest` from PATH only. Before, a file of that name in the current folder ran in
place of the installed program, so a PR could have brought its own `dytest` and its own green.

In dydo itself the list now holds the code of `dydo test` and `dydo merge`, and the merge tests carry DYTEST's tags.

[What dydo merge asks DYTEST](../../../../reference/dydo-merge-dytest.md) has the rules;
[Turn on DYTEST](../../../../guides/turn-on-dytest.md) takes a project from nothing to its first covered merge.

## Files Changed

- `Services/Merge/`: `DytestGreen.cs`, `DytestScope.cs`, `DytestCoverage.cs`, `DytestProcess.cs`, `DytestReply.cs`,
  `MergedChange.cs`, `PythonGlob.cs`, `PullRequestMerge*.cs`, `MergeSources.cs`, `ICommitGraph.cs`, `GitCommitGraph.cs`, `GhApi.cs`
- `Utils/InstalledProgram.cs`
- `Services/AutomaticMerge.cs`, `Services/DytestInstall.cs`, `Services/GitRunner.cs`, `Commands/TestCommand.cs`
- `dytest.profile.json`, `DynaDocs.Tests/Merge/`
- the reference and guide pages above with their `Scaffold/` copies, and this entry
