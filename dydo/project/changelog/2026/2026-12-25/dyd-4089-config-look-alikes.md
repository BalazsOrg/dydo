---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4089 - A name a file system may read as `dydo.json` guards the default branch too

## Summary

`dydo merge` leaves a PR that touches a `dydo.json` in any folder to the user's click, since dydo reads the nearest
one. It compared names letter by letter, so `docs/dydo.jſon`, with a long s, or a `dydo.json` with an invisible
character in it still landed. A file system that ignores case may open such a file as `dydo.json`. Those names are now
refused as well, as is any name that only characters outside ASCII set apart from it, such as `dydoé.json`. A name that only ends like it, such as `mydydo.json`, still lands.

[Merging into the default branch](../../../../reference/dydo-merge-into-master.md) has the rule.

## Files Changed

- `Services/Merge/PullRequestMerge.Master.cs`
- `DynaDocs.Tests/Merge/MasterRefusalTests.cs`
- `dydo/reference/dydo-merge-into-master.md` with its `Scaffold/` copy, and this entry
