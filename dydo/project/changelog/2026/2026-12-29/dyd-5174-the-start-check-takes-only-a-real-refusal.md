---
area: project
type: changelog
date: 2026-12-29
---

# DYD-5174 - The release's start check takes only a real refusal

## Summary

Before anything is published, `lint/start-tool.sh` starts every package and archive and asks its guard to refuse `rm -rf /`.

- It took any output for a refusal that held `"permissionDecision":"deny"` somewhere, with a second answer beside it or without a reason too.
  Now only the one answer that Claude Code and Codex take counts, by the same rule as in the update check.
- It leaves the shell profiles of whoever runs it as they were, and fails if one changed. On Windows, where dydo asks the system for the
  user's folders, it runs only on a GitHub runner.
- When the .NET runtime fails to install and what is left of it cannot be removed, the step stops at once and gives both reasons. The second
  used to hide the first (DYD-5177).
- The release tests notice when any job that a release needs is allowed to fail (DYD-5178), and the server in the download tests ends at once
  (DYD-5176).

## Files Changed

- `lint/start-tool.sh`, `.github/workflows/provision-dotnet-runtime.ps1`
- `DynaDocs.Tests/coverage/tests/`: `test_start_tool.py`, `test_provision_dotnet.py`, `test_release_gates.py`
