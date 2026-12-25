---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4295 - `dydo merge` no longer reads half a character as no text

## Summary

`dydo merge` read text in GitHub's answer that holds half of a character, as JSON can write it (`"\ud83d"`), as absent,
so a required check or a title written that way dropped out without a word. A run that meets such text now ends with an
unhandled exception: a stack trace on stderr and exit `1`, the code of a refusal. GitHub is not known to send such text.

## Files Changed

- `Services/Merge/GitHubJson.cs`
- `DynaDocs.Tests/Merge/DytestGreenTests.cs` and `DytestUnreadableTests.cs`
- This entry
