---
area: project
type: changelog
date: 2026-12-25
---

# DYD-3795 - dydo usage --json says of a cooldown what the text says

## Summary

Each account in [`dydo usage --json`](../../../../reference/dydo-commands-utilities.md#dydo-usage) has a new `cooling`
field, so an account the proxy is cooling down with no end now says why it is `out`. No field is renamed or removed.

`coolingUntil` is now `null` for an account the proxy is not cooling down, even when the proxy sends a retry time for it.

## Files Changed

- `Services/Usage/UsageReader.cs`, `Services/Usage/UsageReport.cs`
- `DynaDocs.Tests/Usage/`
- `dydo/reference/dydo-commands-utilities.md` and this entry
