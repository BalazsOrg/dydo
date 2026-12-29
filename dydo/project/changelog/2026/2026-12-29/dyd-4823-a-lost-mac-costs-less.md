---
area: project
type: changelog
date: 2026-12-29
---

# DYD-4823 - A Mac that GitHub doesn't have costs a release less time

## Summary

Five of six release runs in December lost at least one Mac on the first try. GitHub cancels such a job after 15 minutes, and one time no Mac
came for seven hours.

- **`validation` no longer waits for the builds.** It uses none of the programs and takes nearly two hours. In a long wait for a Mac that time now
  passes beside it, and its result shows even when a build is lost.
- **One Mac builds both Mac programs,** the one for Apple's processors and the one for Intel's. A release asks for three Macs instead of four.
  `lint/build-programs.sh` builds each from a tree without the other's output.
- **A job that failed after an upload can be repeated alone.** Every upload replaces what the last try left.
- **Each build names the archives it uploads,** so nothing else in its folder can reach the release.

Nothing less is checked. Publishing still needs every build, the package checks, `validation`, and the start of each package and archive on a
machine of its own kind.

**A lost job can only be repeated once the whole run has ended.** While `validation` runs, that can take up to two hours.

## The version check reads the right number

The release's version check looked for one `<Version>` in `DynaDocs.csproj`. Since [DYD-4953](../2026-12-28/dyd-4953-start-on-an-older-dotnet.md) the
file also names a version of .NET that way, so the check found two and would have stopped the release. It now reads dydo's own property. Only a
release ran the check on the real files, so nothing had shown it; a test does so now (DYD-5208).

## Files Changed

- `.github/workflows/release.yml`, `lint/build-programs.sh` (new)
- `DynaDocs.Tests/coverage/release_pins.py`, in `DynaDocs.Tests/coverage/tests/` `test_release_gates.py`,
  `test_release_uploads.py` (new) and `test_build_programs.py` (new)
