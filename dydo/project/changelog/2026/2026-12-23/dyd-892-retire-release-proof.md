---
area: project
type: changelog
date: 2026-12-23
---

# DYD-892 - The guard's dormant performance proofs are retired

## Summary

`release_proof.py`, its map, its tests and the manual workflow `guard-performance-proofs.yml` are
gone, as the 4.0.0 spec's rule Y6 asks.

- The suite timed the guard's command reader on inputs of up to 100,000 characters: time had to grow
  in step with length, and one reading had to finish within a second. It bounded memory too:
  allocation had to grow in step with length and stay within 256 MB. It ran by hand only.
- To get the proofs back, start from
  `git show d9b0877ca^:DynaDocs.Tests/Services/BashCommandAnalyzerTests.cs` and port them to the
  rebuilt suite. The `PerformanceProofs` property and the runsettings filter are gone as well.
- It could no longer pass. The test rewrite deleted the proofs it names
  ([DYD-1227](https://linear.app/bodnar-balazs/issue/DYD-1227)).
- `release_proof.py verify` could stamp an old test result as a pass for a newer commit
  ([DYD-892](https://linear.app/bodnar-balazs/issue/DYD-892)). That is gone with it.
- `GuardShellBoundsTests` stays in every run of the suite. It feeds the built guard commands of 1 MiB
  and deep nesting, and fails a case that runs past 20 seconds. It catches a reader that hangs or
  blows up, not one that gets slower. It also caps the child's managed heap at 512 MiB.
- .NET coverage on Linux runs the plain full suite. The filter it took from the map matched no test.
- `csharp_coverage.py` was over the token limit, so its identity functions moved to
  `csharp_identity.py`, unchanged but for six names made public.

## Files Changed

- `DynaDocs.Tests/coverage/csharp_coverage.py`, `csharp_identity.py` and the campaign's tests
- `dydo/guides/testing-measurements.md`, `dydo/guides/testing-strategy.md` and
  `dydo/reference/coverage-tools-measurement.md`
- `skills/engineering/tdd/resources/worked-example.md`: its example test was deleted in the rewrite,
  so the page now says it is a recording and where the trap lives
- Deleted: `release_proof.py`, `release-proofs.json`, `test_release_proof.py` and
  `.github/workflows/guard-performance-proofs.yml`
