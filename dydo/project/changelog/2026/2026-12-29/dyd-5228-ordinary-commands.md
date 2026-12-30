---
area: project
type: changelog
date: 2026-12-29
---

# DYD-5228 - Keep restore flags and get clearer guard messages

## Summary

Agents can keep `--locked-mode` on a .NET restore, use `--ignore-scripts` or `--prefer-offline`
with npm ci or frozen pnpm installs, and use pnpm offline
with a frozen lockfile. A reference between C# projects no longer prompts for package approval.
The [install warning](../../../../understand/guard-system-nudges.md) still covers adding packages.

Bash can discard standard output with `>/dev/null` beside a variable. The guard explains
multiline writes and possible redirects, and asks for a fresh call when a check times out.
Timeouts now refuse the call even on the second check during file analysis (DYD-5254).
Plan-mode guidance names shipped skills, the memory refusal
links to the current repository and comment notices no longer claim the adopter's CI will fail.

## Files Changed

- `Services/InstallCommandAnalysis.cs`, the Bash analyzer and `Commands/GuardCommand*.cs`
- Guard hook, process and install warning tests in `DynaDocs.Tests`
- The [guard command](../../../../reference/dydo-commands-guard.md) and guard system pages
