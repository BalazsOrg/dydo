---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4521 - dydo init keeps its hands off values that look like tables

## Summary

Two faults of `dydo init` and `--join` that exited 0. 3.6.0 has both.

- **`.codex/config.toml` (DYD-4521).** A line that starts with `[` inside a multi-line array or string passed for a
  table header. Init then wrote its `[agents]` keys into the middle of that value, and the file could stop parsing.
  Init now puts them after the value. Where it finds no safe place, it stops and leaves the file as it was.
- **Linked settings files (DYD-4522).** Where `.claude/settings.local.json` and `.claude/settings.json` are one file,
  every second `--join` took the guard hook out. The guard now stays on every run. Where `.codex/hooks.json` is the
  same file as Claude's settings, wiring one host replaced the other's guard. Init now stops, names both files and
  leaves the file as it was: each host needs its own guard command.

## Upgrade steps

None.

## Files Changed

- `Commands/InitCommand.cs`, `Commands/InitCommand.Codex.cs` and `Commands/InitCommand.CodexConfig.cs`
- `DynaDocs.Tests/Integration/Setup/InitHostFileEditTests.cs`, and `DynaDocs.Tests/coverage/dotnet-platforms.json`,
  which has hosted Windows run its link tests
- This entry
