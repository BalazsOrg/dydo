---
area: project
type: changelog
date: 2026-12-09
---

# DYD-2355 - Coverage is a metric: `report coverage` replaces the coverage gate

## Summary

Balazs ruled on 2026-12-09 that coverage is a metric, not a gate: "In 4.0.0 we won't have that."
Files a coverage tool cannot measure are not failures either
([DYD-2355](https://linear.app/bodnar-balazs/issue/DYD-2355)). The coordinator's decisions on
[DYD-2358](https://linear.app/bodnar-balazs/issue/DYD-2358), which Balazs may overrule, set how:

- The testing facade's verb is `report coverage`. `gate coverage` keeps working as a deprecated
  alias through 4.0.0: it runs the same rows, records the operation as `report coverage` and prints
  a deprecation notice to stderr. `gate static` and `gate mutation` are unchanged.
- A coverage run exits 1 only when its own tests fail and 2 only when it produces no report.
  Unreached code, files the tool cannot measure, inventory gaps and modules without measured
  points are notes in the report, exit 0. The cognitive and parameter checks a coverage run
  repeated are gone from it; `gate static` keeps them.
- In the manual `Coverage` workflow, each leg first runs its tests uninstrumented through
  `gap_check.py test`, and only that step decides the leg's job; its `report coverage` step
  continues on error. The union jobs still refuse reports of different or dirty commits and combine
  both platforms. Failed tests a report records, and a missing, partial or gapped report, are notes.

DR 048, DR 068 and DR 046 carry a 2026-12-09 amendment recording the ruling and the decisions. The
testing guides and coverage references now name `report coverage` and describe these exits.

## Upgrade steps for the 4.0.0 release entry

The release captain carries these steps into the 4.0.0 release entry's Upgrade steps. This entry
does not start that release entry.

```markdown
1. Rename the coverage verb. In `dydo.json`, look at `testing.runner`; in every script, CI
   workflow and copied facade invocation the project keeps, replace `gate coverage` with
   `report coverage`, keeping any `--stack` argument. `gate coverage` keeps working through 4.0.0,
   deprecated: it prints a notice to stderr and records the run as `report coverage`.
2. Re-copy the facade. A project that keeps a byte copy of `dydo/reference/gap-check.example.py`
   as its `gap_check.py` copies the new `dydo/reference/gap-check.example.py` over it. A project
   that edited its copy merges the `report coverage` operation and the alias by hand. The example
   manifest, `gap-check.example.json`, changed only the wording of its unavailable rows' reasons.
3. Expect coverage runs to stop failing on coverage. A coverage run now fails only when its own
   tests fail (exit 1) or when it produces no report (exit 2). Unreached lines, unmeasurable files,
   inventory gaps and modules without points are notes. Remove any CI step or script that treated
   a coverage exit as a coverage verdict, and run `gate static` where the cognitive and parameter
   limits must hold.
```

No change in this entry renames a term mechanically across documents a project merges, so it has
no merge normalisations.

## Files Changed

Code hop (`dd41e57f9d28fece0348a2f624a8b29bca07da65`): `.github/workflows/coverage.yml`,
`Commands/GuardCommand.WorkerLane.cs`, `DynaDocs.Tests/coverage/coverage_artifacts.py`,
`DynaDocs.Tests/coverage/coverage_union.py` (new), `DynaDocs.Tests/coverage/csharp_coverage.py`,
`DynaDocs.Tests/coverage/dotnet_platform.py`, `DynaDocs.Tests/coverage/gap_check.py`,
`DynaDocs.Tests/coverage/gate_adapter.py`, `DynaDocs.Tests/coverage/gate_policy.py`,
`DynaDocs.Tests/coverage/python_platform.py`, `DynaDocs.Tests/coverage/report.py`,
`DynaDocs.Tests/coverage/statechart_platform.py`,
`DynaDocs.Tests/coverage/tests/test_coverage_metric.py` (new),
`dydo/reference/gap-check.example.json`, `dydo/reference/gap-check.example.py`.

Docs hop: `dydo/project/decisions/046-executable-specifications-specifier-and-commit-addressed-hops.md`,
`dydo/project/decisions/048-one-level-static-gates-certainly-wrong-no-escape-hatch.md`,
`dydo/project/decisions/068-gate-set-mutation-over-coverage-changed-files-only.md`,
`dydo/guides/testing-strategy.md`, `dydo/guides/testing-facade.md`,
`dydo/guides/testing-measurements.md`, `dydo/reference/coverage-tools-running.md`,
`dydo/reference/coverage-tools-coverage.md`, `dydo/reference/coverage-tools-platforms.md`,
`dydo/reference/coverage-tools-statics.md`, `dydo/reference/coverage-tools-results.md`, and this
entry.

## Related

- [DR 068 - The Gate Set](../../../decisions/068-gate-set-mutation-over-coverage-changed-files-only.md) - G1 and its 2026-12-09 amendment
- [Testing Facade](../../../../guides/testing-facade.md) - the `report coverage` grammar and exits
- [Changelog](../../_changelog.md) - Releases and the Upgrade steps rule
