---
area: project
type: reference
---

# DYD-3381 round 3 - the fix for DYD-3459's three blockers

[DYD-3459](https://linear.app/bodnar-balazs/issue/DYD-3459) failed
[the round-2 fix](./dyd-1741-test-tooling-setup-workflow-round-2.md), `af079a95`, with three blockers.
The checkpoint on DYD-3381 scoped this round strictly to those three and to one sentence that
[DYD-3458](https://linear.app/bodnar-balazs/issue/DYD-3458) named. The fix is `385d629ec`, on base
`f37633eef77451bd9bfe1c94c29219762c3117eb`. This record is the author's; it claims no independent review.

## What changed

| Blocker | Fix | Plants |
|---|---|---|
| B1 (B4 open): traversal through `\` and through native selection keys | `workflow_fixtures.contained` reads a path with both `/` and `\` as separators and rejects a root, a drive, an empty part and `..`. `within` checks that the resolved path stays under the private root. The TRX destination passes both before its folder is made. Every native selection key passes both, for the repository and for the private checkout, before anything is copied | T1, T2 below |
| B2 (B1 open): the producer's Windows branch | the test runs the preflight step's own script in a private checkout, on a modelled Windows runner (`workflow_fixtures.WINDOWS_RUNNER`). The model fixes only what the runner provides: `sys.platform`, `git`'s view of a clean checkout at the dispatched commit, setup-python's pinned version and the locked packages, and setup-dotnet's SDK, read from the job's own `setup-dotnet` step. Any other command the script runs fails it. The test reads `GITHUB_OUTPUT` and requires the key the test command consumes to hold exactly the selected tests in dotnet test's filter syntax. A leg job may not carry `continue-on-error` | W41 (`native == 'linux'`), W42 (job-level `continue-on-error: true`) |
| B3 (B2 open): union download and order | the one download's `path` must be the selection's `--staging`, and the steps must run in this order: download, selection, combine, upload | W43 (download into `coverage-legs-new`), W44 (the .NET union's upload moved before its combine) |

The helpers moved into `workflow_fixtures.py` to keep `test_coverage_workflow.py` under 20,000 bytes.

**DYD-3458.** The round-1 record's line 17, and the same sentence in round 2, now limit the claim to
the edits each table lists. B5 had a source check only, and a plant tests the one edit it makes.

## Red-check record

On `385d629ec`, W01-W44, R01 and R02 each reddened the row they name. `git status` was clean after
the batch.

The traversal plants ran under an isolated `TMPDIR`, `/var/tmp/dyd3381/iso/tmp`, by `traversal.sh`,
kept out of the repository. After each run the whole isolated tree was searched for anything named
`sentinel`:

| Plant | Edit | Red row and reason | Sentinels |
|---|---|---|---|
| T1 | the Windows results folder `DynaDocs.Tests/coverage/results/..\..\..\..\..\sentinel`, on a copy of `coverage.yml` | the Windows .NET row: `… is outside DynaDocs.Tests/coverage/results`, before any folder is made | 0 |
| T2 | the native key `../../sentinel/missing.cs` added to `dotnet-platforms.json`, then restored and compared byte for byte | the Windows .NET row: `the selection names a native source outside the checkout: '../../sentinel/missing.cs'`, before any copy | 0 |

This host is Linux, where `\` is a filename character, so T1 shows the refusal, not the Windows
escape it prevents.

## Gates

| Gate | Result |
|---|---|
| `CoverageWorkflowTests` | 8 of 8, 0.9 s, through the facade |
| Full .NET suite | no .NET file changed since `4b03c2a6a` (4773 passed, 39 skipped, 0 failed); not rerun |
| Hosted Python static gate (Linux) | **red** on `af079a95`: `python static: FAILED (child exit 1)`. The log tail does not name the finding; it is in that run's result artifact |
| Local Python and Node static gates | unrun: the toolchain install waits on Balázs's approval, and no install is retried |

## After the round-4 PASS: sync and the static gate's cause

Round 4 ([DYD-3460](https://linear.app/bodnar-balazs/issue/DYD-3460)) passed `9ed2f9ce`. The branch then
merged `feature/dydo-4-0-0` at `f98d4d465257ede8be8b25723b7216bf02ebc5e8` (merge `2190c4e6e`), and
`9c0354f8f` fixes the two findings of the red hosted Python static gate.

**Diagnosis.** The hosted logs give only exit 1 and keep no artifact.
- An existing interpreter on this host already held exactly the locked closure (complexipy 8.0.0,
  radon 6.0.1, ruff 0.16.6, vulture 2.16). Nothing was installed or linked.
- Through it, the gate's own collectors ran read-only (`-B`, ruff `--no-cache`) on this ticket's Python
  files: `python_metrics.py` with `gate_collect`'s limits, `ruff check --isolated --select F`, and
  `vulture` over the coverage tooling.
- They found two findings:
  1. `test_every_union_job_combines_its_legs_reports_for_the_dispatched_candidate`: cognitive 28 > 20.
     Round 3's order and path checks raised it. It now delegates to two assertion helpers, with no
     assertion changed.
  2. `import runpy` unused in `test_coverage_metric.py` (ruff F401, vulture 90%). On the feature tip, its
     only user was the hung-report test inside `CoverageWorkflowTests`, so the narrow wipe orphaned it,
     as it did `import re`. The import goes with the class.
- After the fix, no method is over 20 cognitive or 7 parameters, no module is over 20, there is no nested
  ternary, and ruff passes. Vulture reports only the two entries `gate_collect` already witnesses
  (`startup_from_environment`, `cb`).
- The full `gap_check.py gate static --stack python` could not run here. It requires the worktree's own
  `.static-gates/python`, which is the install that waits on approval; it returned exit 2 for that
  missing interpreter. No environment was linked in its place. The hosted gate on the pushed head is the
  confirming run.

**Gates on `9c0354f8f`:**
- The full .NET suite, through `run_tests.py` under the gate lock and the 8G cap: `Passed: 5126, Skipped: 39, Failed: 0`, 19 m 53 s, exit 0.
- `CoverageWorkflowTests` 8/8.
- setup-skills 11/11. The Node stack's only failures are the two inherited lint-plugin files.
- The union plants W09-W11, W26-W29, W37-W39, W43 and W44 all redden the refactored row.
- The full Python stack, 278 tests, has 10 failures, all outside this ticket:
  - nine need `coverage` or c8, which this worktree lacks;
  - DYD-3376's `test_teardown_ends_a_hung_facade…` failed once under a load average of 65 and passed alone.

**Composition.**
- `git merge-tree` with the feature tip is clean.
- The only change to `test_coverage_metric.py` is the narrow deletion.
- With #482's head `8b600567c`, `git merge-tree` conflicts in `test_coverage_metric.py`, as the
  coordinator expected. The agreed order is #482 first: it splits the shared file while keeping this
  class's surrounding lines unchanged, so this deletion still applies.

## DYD-3552: #482's split, integrated

The hosted token-limit gate failed `9c0354f8f`. Its only failing file was `test_coverage_metric.py`:
58,740 bytes, against 5,000 tokens. [DYD-3552](https://linear.app/bodnar-balazs/issue/DYD-3552) took
[DYD-3378](https://linear.app/bodnar-balazs/issue/DYD-3378)'s published split instead of making a
second one.

`3519379981` merges `origin/dyd-3378-tooling-csharp` at `f40cb3312dcdf694ba1e6673c0a4135eab30a7f5`,
non-force:
- parents `dc38b781e` and `f40cb3312`, tree `f673ba41e`;
- no conflict: the split kept this class's surrounding lines unchanged.

**Composed shared file.** `test_coverage_metric.py` is 9,976 bytes. It holds `PointlessModuleTests`
and `RecordedTestVerdictTests`. `CoverageWorkflowTests`, `_workflow_steps`, `_job_keys`, `import re`
and `import runpy` are gone, and `CoverageWorkflowTests` exists only in `test_coverage_workflow.py`.

**Inventory.** Unittest discovery, loaded without running, gives 306 ids on `f40cb3312` and 309 here.
The difference is exactly this ticket's change: the five old `test_coverage_metric.CoverageWorkflowTests`
ids out, the eight `test_coverage_workflow` ids in. All 301 others are identical.

**Sizes.** No file this branch adds or changes against `f98d4d465` is over 20,000 bytes. The largest
is #482's record at 19,739, then `test_coverage_workflow.py` at 19,390.

**Static.** The gate's collectors ran read-only through the already provisioned locked interpreter,
over all 14 changed Python files:
- no method or module over the limits, and no nested ternary;
- `ruff --select F` passes;
- vulture shows only the two lines `gate_collect` witnesses.

**Tests.** The focused facade run (`-k test_coverage_`, 37 tests) fails only the 8 inherited
`coverage`/c8 tests #482's owner reported. The eight workflow rows pass. The merge changed only Python
tests and review records, so the full .NET suite on `9c0354f8f` (5126 passed, 0 failed) still covers
.NET. Node is unchanged. Heavy suites were not rerun on the loaded host; hosted CI is the full run.

**#482's isolation fix (DYD-3558).** `0f41cdfc5` merges `088f0cbf5ebee6160f3af423138986bba3bc150f`,
non-force, with no conflict: parents `2bdb26047` and `088f0cbf5`, tree `2694b523a`.
- Against `088f0cbf5`, the shared file differs only by this ticket's 146-line removal; it is now
  10,081 bytes. The fixture and split files equal #482's, so `child_environment()` is kept at every
  launch site. This ticket's own files are unchanged.
- **Train.** #482 onto `f98d4d465` gives `34e1b11fc`, #482's own tree. #486 onto that gives `2694b523a`,
  the head's tree, the same as #486 straight onto feature.
- **Checks:**
  - discovery finds the same 309 ids;
  - no changed file is over 20,000 bytes (#482's record, unedited, is at 19,995);
  - the pinned collectors find nothing new;
  - `CoverageWorkflowTests` passes 8/8.

**#482's Git and Node isolation fix (DYD-3566).** `9b0c03401` merges
`b904a165ed6d07a6e2e2e092ff32d7ef62be1a76`, non-force, with no conflict: parents `dde29fce6` and
`b904a165e`, tree `835c28c42`.
- Against `b904a165e`, every other coverage test file differs only by this ticket's 146-line removal.
  The shared file is 10,099 bytes.
- Every Node launch and the union's git now take `bounded_environment(case)`, which also covers the
  c8 dumps test. The `python_suite` rows keep `child_environment()`.
- **Train.** #482 onto `f98d4d465` gives `284b9030f`. #486 onto that gives `835c28c42`, the same as #486
  straight onto feature.
- **Checks:** the same 309 ids; nothing over 20,000 bytes (#482's record, unedited, is at 19,999); the
  pinned collectors find nothing over the 15 changed Python files; `CoverageWorkflowTests` 8/8.
