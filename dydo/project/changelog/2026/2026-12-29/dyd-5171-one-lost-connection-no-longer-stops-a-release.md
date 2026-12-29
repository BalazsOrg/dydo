---
area: project
type: changelog
date: 2026-12-29
---

# DYD-5171 - One lost connection no longer stops a release on every machine

## Summary

A connection reset on one machine failed its .NET download and cancelled the same check on all the others, both Macs among them, which GitHub
seldom has free.

- The machines of `build` and `start-packages` in `release.yml` no longer stop each other. A failure on any of them still keeps everything from
  being published.
- `provision-dotnet-runtime.ps1`, which CI and the release use, tries the .NET runtime four times, with pauses of 5, 15 and 45 seconds, and waits
  at most 30 seconds for an answer from Microsoft's download address. After the last try it fails and names the address and the reason.
- Before each further try it removes what the failed one added. Microsoft's installer takes a runtime folder that is there for a whole one, so
  a try after a broken archive would otherwise pass with half a runtime.

## Files Changed

- `.github/workflows/release.yml`, `.github/workflows/provision-dotnet-runtime.ps1`
- `DynaDocs.Tests/coverage/tests/test_provision_dotnet.py` (new) and `test_release_gates.py`
- `dydo/reference/coverage-tools-provisioning.md`
