---
area: project
type: changelog
date: 2026-12-24
---

# DYD-3496 - dydo merge asks DYTEST

## Summary

`dydo merge` now asks DYTEST before a change to covered source lands, on a feature branch and on the default
branch. Covered source is what `gate.sources` in the project's `dytest.profile.json` lists and `gate.exclusions` does
not. For such a PR it needs a green for the tree that lands, made in the folder it runs in. A red, a missing green, an
error or a DYTEST that is not installed each stop the merge with the reason. Where a new green is what is missing, the
refusal prints the steps to run. A profile DYTEST itself refuses to load stops a change to source too, unless its
gate is turned off.

Every other PR merges as before, and a note says that DYTEST does not cover it. A project without a profile needs no
DYTEST. A PR cannot change a listed file and take it off the list at once, nor take a listed file away while it adds
source that is not listed.

In dydo itself the list now holds the code of `dydo test` and `dydo merge`, and the merge tests carry DYTEST's tags.

[What dydo merge asks DYTEST](../../../../reference/dydo-merge-dytest.md) has the rules;
[Turn on DYTEST](../../../../guides/turn-on-dytest.md) takes a project from nothing to its first covered merge.

## Files Changed

- `Services/Merge/`: `DytestGreen.cs`, `DytestScope.cs`, `DytestCoverage.cs`, `DytestProcess.cs`, `DytestReply.cs`,
  `MergedChange.cs`, `PythonGlob.cs`, `PullRequestMerge*.cs`, `MergeSources.cs`, `ICommitGraph.cs`, `GitCommitGraph.cs`
- `Services/AutomaticMerge.cs`, `Services/DytestInstall.cs`, `Services/GitRunner.cs`, `Commands/TestCommand.cs`
- `dytest.profile.json`, `DynaDocs.Tests/Merge/`
- the reference and guide pages above, the working-tree standard and the glossary with their `Scaffold/` copies,
  `dydo/understand/work-model.md` and this entry
