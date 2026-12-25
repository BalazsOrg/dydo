---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4390 - Pull requests meet the static gate the release runs

## Summary

The release refuses a static finding in any file changed since the last published release. Pull requests
met less than that: three of the five stacks, judged by the pull request's own files. A piece of code
copied between two test files so reached the release candidate with every check green, and would have
stopped the release.

- **`static-gate.yml`** runs the release's two commands on every pull request and push, over every stack
  and the same files. It takes the place of the three partial gates in `ci.yml`. A test keeps its
  commands equal to the release's.
- **The copied code is gone.** The two test servers that held it now share one, `LoopbackServer`.

A pull request can now be red for a finding its own files do not hold, when it left the finding in
another file changed since the last release. The release would refuse it for the same reason.

## Files Changed

- `.github/workflows/static-gate.yml` (new), `.github/workflows/ci.yml` and
  `.github/actions/changed-static/` (gone)
- `DynaDocs.Tests/LoopbackServer.cs` (new), `DynaDocs.Tests/Map/`, `DynaDocs.Tests/Usage/` and
  `DynaDocs.Tests/Survey/SurveyCommandTests.cs`
- `DynaDocs.Tests/coverage/tests/test_release_gates.py`
- `dydo/guides/testing-facade.md`
