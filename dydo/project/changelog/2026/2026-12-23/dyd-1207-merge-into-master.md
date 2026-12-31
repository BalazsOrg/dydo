---
area: project
type: changelog
date: 2026-12-23
---

# DYD-1207 - `dydo merge` lands a two-way PR on master

## Summary

`dydo merge` merges a PR into the default branch, `master` or `main`, without the user's click when the
PR is two-way and its evidence is complete
([reference](../../../../reference/dydo-merge-into-master.md)). It refuses a one-way PR, an unclear door,
a change to what guards the branch, and a head that lacks the branch's current tip. The landing moves the
branch only from the tip that was checked. A required check that a ruleset ties to an app now counts only
when that app ran it, for a merge into a `feature/*` branch too. A DYTEST receipt and a landing walkthrough are printed as not
checked.

## Upgrade steps

1. The route stays shut until `dydo.json` on the default branch lists `guardPaths`: the paths whose change
   needs the user's click. The user decides the entries;
   [the reference](../../../../reference/dydo-merge-into-master.md#the-list) says what to list.

## Files Changed

- `Services/Merge/PullRequestMerge*.cs`, `DoorLine.cs`, `CommitChecks.cs`, `RevertedLanding.cs`, `ICommitGraph.cs` and `GitCommitGraph.cs`
- `Commands/MergeCommand.cs`, `Commands/HelpCommand.cs` and `Models/DydoConfig.cs`
- `DynaDocs.Tests/Merge/MasterMerge.cs`, `MasterRouteTests.cs`, `MasterRefusalTests.cs`, `MergeTargetTests.cs`, `RealMerge.cs`, `RevertedLandingCase.cs` and `FakeCommits.cs`
- Both copies of `dydo-merge-into-master.md`, the pages that point to it, `configuration.md`, DR 061's banner, `writer-handoff.md` and this entry
