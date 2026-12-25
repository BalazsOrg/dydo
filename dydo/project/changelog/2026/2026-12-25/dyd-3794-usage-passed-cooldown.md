---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3794 - dydo usage says when a cooldown's reported end has passed

## Summary

[`dydo usage`](../../../../reference/dydo-commands-utilities.md#dydo-usage) said `cooling down, no end reported` for an
account that the proxy still cools down after the end it gave. It now says `cooling down past its reported end` with that
time, and `--json` keeps it in `coolingUntil`. The return time is unchanged: a passed end proves no return.

## Files Changed

- `Services/Usage/Cooldown.cs`, `Services/Usage/AccountUsage.cs`, `Services/Usage/UsageReader.cs`,
  `Services/Usage/UsageReport.cs`
- `DynaDocs.Tests/Usage/UsageReturnTimeTests.cs`
- `dydo/reference/dydo-commands-utilities.md` and this entry
