---
area: project
type: reference
---

# DYD-3402 - The OpenCover join and point-ownership tests, rebuilt from the spec

[DYD-3402](https://linear.app/bodnar-balazs/issue/DYD-3402), part 3b of
[DYD-3329](https://linear.app/bodnar-balazs/issue/DYD-3329) under
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), on base `f0ba2c460`
(`origin/feature/dydo-4-0-0`). It copies the method in [DYD-1734's record](./dyd-1734-guard-hook-rebuild.md).
This record is the author's; it claims no independent review. The plant table is in
[the companion record](./dyd-1741-test-tooling-csharp-join-plants.md).

## What ran

1. **No wipe.** The area had no current tests. The trap pass read `test_csharp_join.py` from before its
   deletion in `6225915e4` (DYD-1199).
2. **Boundary cases.** Three test files and a fixture module sit under `DynaDocs.Tests/coverage/tests/`.
   - Rows drive `csharp_join.coverage_methods` and `join_methods`, the two calls the C# campaign makes, on a
     made-up project.
   - The project holds an assembly with maintained, generated and package documents, an OpenCover session
     written as escaped XML, and portable-PDB points with real checksums of real files.
   - Join rows read their coverage through `coverage_methods`, with the structural tokens excluded where the
     campaign excludes them.
   - Expected values come from the spec text; no message wording is asserted.
3. **Tags.** Each method's docstring carries one `Job:`, true of every row.
4. **Red check.** 53 plants; every method is named by one. 52 are red. J02 survives by design, and J23 is that
   row's red check (see Findings).

Each rejection subcase changes one element of a report the reader accepts, chosen so only the rule it breaks
can refuse it. Plants C07, C08 and J12 first survived on inputs a second check also refused; their inputs
were changed until they did not.

## Round 1

[DYD-3416](https://linear.app/bodnar-balazs/issue/DYD-3416) failed `8ed22c0a` with five blockers. The fix
`6e6a139a7` closes them:
1. **Branches and pairs.** Branches are checked through the join by origin line and visits, and two bodies
   have different origin lines. The lambda row checks each logical owner's physical identity (C24, C24j).
2. **The expression-bodied property trap is restored.** That is a declaration from column 0 containing the
   authored span from column 12, and its twin, a declaration ending inside the owner (J18).
3. **Structural accounting runs through the reader.** The report omits the structural member, and the reader
   excludes it as the campaign does (J19). The generated-flag getter and constructor (J20, J21), the method
   with no visible point (J22) and the report's native complexity (C25) are restored as traps.
4. **Every schema field is checked on its own.** Each required sequence and branch field is omitted in its
   own subcase. A missing `uid` (C26), a branch on the right line of the wrong file (C27), AltCover's
   `vc=-2`, and a positive twin for two points on one line (C28) are added. The exclusive-end row is now
   tagged as a trap, not derived from `positions.py`.
5. **The mixed-origin row is red-checked** by J23, a behavioural regression; J02 stays as evidence.

DYD-3419, a should (the temp root checked before allocation), is folded into the fixture.

## Round 2

[DYD-3420](https://linear.app/bodnar-balazs/issue/DYD-3420) failed `8eb767d8` with two blockers. The fix
`a0e915d0d` closes them:
1. **The property's refusal twin is red-checked.** J18 reddens the method on its first call, before the
   twin runs. J24 reads the declaration check as overlap instead of containment: the declaration ending at
   20:30 overlaps the owner, so the twin is no longer refused and the row fails for that.
2. **A realistic structural case.** The structural row now uses a record's synthesized auto getter
   (`R::get_Auto()`) and copy constructor (`R::.ctor(R)`), as the old row did, read through the reader
   without coverage. Two plants check it:
   - J19 is now the faithful move: each method's coverage is read before the structural check, and the
     excluded getter fails on missing coverage.
   - J25 requires coverage only for the copy constructor, and fails on it.

All 53 plants were rerun on `a0e915d0d`.

**Corrected:** round 0 said the property row was "covered" and that nothing was dropped. Neither held. The
property trap, the generated-flag rows, the hidden-point row and the native-complexity check had been lost;
round 1 restores all four.

**The hosted `python-tests (ubuntu-24.04)` failure at `8ed22c0a`.** The suite passed (102 run), and the
`Canonical Python static gate` step failed, with no findings in the log or any artifact. Ruff, vulture and the
metrics tools are not installed here (DYD-3389), so the gate cannot run locally. An AST stand-in for vulture
finds one likely cause: `csharp_join_fixtures.py` defined `SEQUENCE` and nothing read it. Round 1 reads it.
The same stand-ins find no unused import, unread argument, nested ternary or function over 7 parameters in
the four files at `6e6a139a7`.

## Behaviours and where they are tested

| Spec source | Behaviour | Method |
|---|---|---|
| coverage-tools-measurement.md schema | each maintained method read by token and signature, with lines, branch origin lines and visits | `test_each_maintained_method_is_read_by_its_token_with_its_lines_and_branches` |
| same | two distinct points on one line are that line | `test_distinct_sequence_points_on_one_line_are_one_line_at_its_highest_visit_count` |
| same | eligibility: maintained points only; structural members excluded | `test_a_method_with_no_maintained_point_is_not_required`, `test_a_structural_member_is_not_required` |
| same, each element | Module, File, Method, SequencePoint, BranchPoint rejections | `RejectedReportTests` (6) |
| coverage-tools-measurement.md origins | only maintained points count; mixed origin refused; checksums | `OriginTests` (3) |
| testing-measurements.md .NET | a point and a branch go to the member whose emitted body owns them; a field initializer to its constructor | `OwnershipTests` (2) |
| coverage-tools-measurement.md | a record's synthesized getter and copy constructor, absent from the report, are audited, not counted | `test_a_records_synthesized_getter_and_copy_constructor_are_audited_and_not_counted` |

## Traps

Ported from the old `test_csharp_join.py` as rows tagged `trap:`:
- the report keeps no native complexity;
- a member whose whole body is a lambda;
- the expression-bodied property inside its containing declaration, with its refusal twin;
- ownership the join cannot explain;
- a generated getter or constructor without SourceBehavior is never excused;
- a method with no visible point is accounted, not excluded by origin;
- points the join cannot account for.

The exclusive span end is a trap of its own. Dropped: none.

## Out of area

| Behaviour | Goes to |
|---|---|
| The campaign that writes the report and calls the join; the row's exits | 3a, DYD-3378 |
| The GateMetrics producer, which emits the source facts, origins and checksums | 3c |
| `positions.utf16_column` and `canonical_text`, read by the Python and TypeScript metrics | 2a, DYD-3389, and part 5, DYD-3380 |
| The partition of the joined bodies between platforms | part 4, DYD-3379 |

## Findings

1. **Bug [DYD-3412](https://linear.app/bodnar-balazs/issue/DYD-3412).** The schema rejects an unknown token,
   and `coverage_methods` skips it. The spec-derived proof is on the Bug: a report holding every eligible
   method plus a token the assembly lacks is accepted. No suite row asserts silent acceptance.
2. **The mixed-origin check has a second guard for every real input.** A method mixing a maintained point
   with a generated or package one always names a document the source inventory lacks. "Maintained document
   absent from source inventory" refuses it too, and the GateMetrics facts keep such documents out of the
   files. So J02, which deletes the check, survives. J23 drops the non-maintained points of a mixed method
   instead, which is the plausible regression, and the row goes red. DYD-1742 may keep or fold the check.

## Hermeticity

The rows run in process and start no child, so the only environment input is the temp folder.
- Each case checks the temp folder is not the filesystem root before allocating under it.
- Every path and signature in the made-up reports is XML-escaped or quoted.
- The first hostile run, before that escaping, failed 35 subcases on malformed XML, with a `TMPDIR` holding
  `"`. That is this area's control.

**Hostile run** on `6e6a139a7`. The driver is kept out of the repository; its folder is
`/var/tmp/dyd3402-hostile-r2`. The test process ran with:
- hostile `HOME` and `XDG_CONFIG_HOME`, holding git configs with marker hooks;
- `GIT_DIR`, `GIT_WORK_TREE` and `GIT_INDEX_FILE` set;
- `BASH_ENV`, `ENV`, proxies, `CLASSPATH` and `JAVA_TOOL_OPTIONS`;
- `TMPDIR` set to `we"ird tmp é`.

The area passed 24 of 24, and a SHA-256 listing of the hostile folder before and after differed in nothing.
Round 2 reran it on `a0e915d0d` (`/var/tmp/dyd3402-hostile-r3`): 24 of 24, again no difference.

## Refusals

None.

## Counts and times

| | Files | Rows | Run time |
|---|---|---|---|
| Before (base `f0ba2c460`) | none | 0 | - |
| Deleted earlier, read for traps (`6225915e4^`) | 1 | 9 | not run |
| Round 0 at `6230f75c4` | 2, plus `csharp_join_fixtures.py` | 19 | about 0.02 s |
| Round 1 at `6e6a139a7` | 3, plus `csharp_join_fixtures.py` | 24 | about 0.02 s |
| Round 2 at `a0e915d0d` | 3, plus `csharp_join_fixtures.py` | 24 | about 0.02 s |

Runner: `python3.14 -m unittest discover -s DynaDocs.Tests/coverage/tests -p 'test_csharp_*.py'` under
`systemd-run --user --scope -p MemoryMax=4G -p MemorySwapMax=0`.
