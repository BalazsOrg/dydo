---
area: project
type: changelog
date: 2026-12-28
---

# DYD-4978 - The release updates the last release before it publishes

## Summary

Before anything is published, each of the release's five machines now does what a user does. It installs the last release from
NuGet, sets up a project with it, runs `dotnet tool update` to the packages about to go out, and then calls the hook commands
that the old release had written for Claude and Codex. Each has to let `git status` through and refuse `rm -rf /`. Until now the
release only started a fresh install, so an update that left a project's hooks without a guard would have gone out.

CI does the same on Linux x64 for every pull request. It packs dydo as version 99.0.0, so that there is always an update to it.

The test of the package check no longer borrows the machine's shell for its sample programs, so it also passes on Alpine Linux.
It is skipped where the check itself cannot run.

## Files Changed

- `lint/update-tool.sh` (new) and `DynaDocs.Tests/coverage/tests/test_update_tool.py` (new)
- `.github/workflows/release.yml` and `.github/workflows/ci.yml`
- `DynaDocs.Tests/coverage/tests/test_release_gates.py` and `test_check_packages.py`
