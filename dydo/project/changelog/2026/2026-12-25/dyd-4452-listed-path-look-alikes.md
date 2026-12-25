---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4452 - A look-alike of a path in `guardPaths` guards the default branch too

## Summary

`dydo merge` leaves a PR that changes a path in `guardPaths` to the user's click. It compared the names as git holds
them, so `.github` with an invisible character in it, or `.github/workflowſ` with a long s, still landed. A file system
that ignores case or skips such characters may read them as the listed path. They are now refused as the listed path is,
and so are the ligatures and the forms of an accented letter that a file system may read as the same name.

A name with another letter, such as `.githubé`, is another name and still lands.

[Merging into the default branch](../../../../reference/dydo-merge-into-master.md) has the rule.

## Files Changed

- `Services/Merge/Disguise.cs`, `Services/Merge/PullRequestMerge.Master.cs`
- `DynaDocs.Tests/Merge/LookAlikePathTests.cs`
- `dydo/reference/dydo-merge-into-master.md` with its `Scaffold/` copy, and this entry
