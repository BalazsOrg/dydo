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
