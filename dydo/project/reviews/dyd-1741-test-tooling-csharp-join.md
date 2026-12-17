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
2. **Boundary cases.** Three commits add two test files and a fixture module under
   `DynaDocs.Tests/coverage/tests/`: `e244e252f`, `0df885c7d` and `6230f75c4`.
   - Rows drive `csharp_join.coverage_methods` and `join_methods`, the two calls the C# campaign makes, on a
     made-up project.
   - The project holds an assembly with maintained, generated and package documents, an OpenCover session
     written as XML, and portable-PDB points with real checksums of real files.
   - The join rows read their coverage through `coverage_methods`, as the campaign does.
   - Expected values come from the spec text; no message wording is asserted.
3. **Tags.** Each method's docstring carries one `Job:`, true of every row.
4. **Red check.** 39 plants: 38 red, one survivor (J02; see Findings).

Each rejection row changes one element of a report the reader accepts. That element is chosen so only the
rule it breaks can refuse it: a file row no point refers to, a `+`-signed token, and an equal candidate
that is a constructor. Plants C07, C08 and J12 first survived on inputs that a second check also refused.

## Behaviours and where they are tested

| Spec source | Behaviour | Method |
|---|---|---|
| coverage-tools-measurement.md schema | each maintained method is read by decimal token and signature, with its lines' visit counts and every branch | `test_each_maintained_method_is_read_by_its_token_with_its_lines_and_branches` |
| same | a method with no maintained point is not eligible | `test_a_method_with_no_maintained_point_is_not_required` |
| same | a SourceBehavior structural member is not eligible; unclassified, its absence fails | `test_a_structural_member_is_not_required` |
| same, `Modules/Module` | exactly one module by name; a known alias; the original SHA-1 | `test_the_module_must_be_the_one_original_assembly` |
| same, `Files/File` | a unique uid and a fullPath in the PDB document table | `test_each_report_file_must_be_a_pdb_document_once` |
| same, `Method` | a decimal token, unique, with its signature | `test_each_method_must_carry_a_known_unique_token_and_its_signature` |
| same, `SequencePoint` | nine fields, nonnegative, sl at least 1, a PDB-owned line, no duplicate identity | `test_each_sequence_point_must_be_complete_nonnegative_owned_and_unique` |
| same, `BranchPoint` | eight fields, a PDB-owned line, a uspid new in the module | `test_each_branch_point_must_be_complete_owned_and_its_uspid_new_in_the_module` |
| same | `Missing physical token coverage` | `test_an_eligible_token_missing_from_the_report_fails` |
| coverage-tools-measurement.md origins | only maintained points count; generated and package methods are excluded by origin | `test_only_maintained_points_count_and_other_origins_are_excluded_by_origin` |
| same | a mixed-origin method is a measurement error | `test_a_method_mixing_a_maintained_point_with_another_origin_is_a_measurement_error` |
| same | a maintained document must match its PDB SHA-256 or SHA-1 | `test_a_maintained_document_must_still_match_its_pdb_checksum` |
| testing-measurements.md .NET | a point and a branch go to the member whose emitted body owns them | `test_each_point_and_branch_goes_to_the_member_whose_emitted_body_owns_it` |
| same | a field initializer goes with its constructor | `test_a_field_initializer_goes_with_its_constructor` |
| same, `positions.py` spans | spans end exclusively | `test_a_point_on_a_members_end_column_is_outside_it` |
| coverage-tools-measurement.md | a structural member is accounted with its evidence, not counted | `test_a_structural_member_is_audited_with_its_evidence_and_not_counted` |

## Traps

Ported from the old `test_csharp_join.py` as boundary rows, each tagged `trap:`:
- **A member whose whole body is a lambda.** It owns its emitted body, and the lambda owns its own.
- **Ownership the join cannot explain.** A declared member in another file or on a disjoint span, two
  equal candidates, and a duplicate declared member all stop the join.
- **Points the join cannot account for.** A named member without SourceBehavior is never excluded, a PDB
  point the coverage lacks stops the join, and so does an authored method no emitted body maps to.

The old row on expression-bodied properties is covered by the declared-member ownership rows above.
Dropped: none.

## Out of area

| Behaviour | Goes to |
|---|---|
| The campaign that writes the report and calls the join; the row's exits | 3a, DYD-3378 |
| The GateMetrics producer, which emits the source facts, origins and checksums | 3c |
| `positions.utf16_column` and `canonical_text`, read by the Python and TypeScript metrics | 2a, DYD-3389, and part 5, DYD-3380 |
| The partition of the joined bodies between platforms | part 4, DYD-3379 |

## Findings

1. **Bug [DYD-3412](https://linear.app/bodnar-balazs/issue/DYD-3412).** The schema rejects an unknown
   token. `coverage_methods` skips any token outside the eligible set, one the assembly lacks included. No
   row asserts the spec here, since it would be red on today's code.
2. **J02 survives: the mixed-origin check has a second guard for every real input.** A method mixing a
   maintained point with a generated or package one always names a document the source inventory lacks, so
   "maintained document absent from source inventory" refuses it too. Only a document classified two ways
   at once would reach the mixed-origin check alone, and the reader already refuses that. DYD-1742 may keep
   or fold the check.
3. **No message wording asserted.** Rows assert a `ValueError` and the inputs are built so only the
   intended rule can raise it. Three plants (C07, C08, J12) proved the first inputs did not do that, and
   the inputs were changed until they did.

## Hermeticity

The rows run in process and start no child, so the only environment input is the temp folder.
- Each case allocates under it and checks that it is not the filesystem root.
- Every path and signature in the made-up reports is XML-escaped or quoted.
- The first hostile run, before that escaping, failed 35 subcases on malformed XML, with a `TMPDIR` holding
  `"`. That run is this area's control.

**Hostile run** on `6230f75c4`. The driver is kept out of the repository; its folder is
`/var/tmp/dyd3402-hostile`. The test process ran with:
- hostile `HOME` and `XDG_CONFIG_HOME`, holding git configs with marker hooks;
- `GIT_DIR`, `GIT_WORK_TREE` and `GIT_INDEX_FILE` set;
- `BASH_ENV`, `ENV`, proxies, `CLASSPATH` and `JAVA_TOOL_OPTIONS`;
- `TMPDIR` set to `we"ird tmp é`.

The area passed 19 of 19, and a SHA-256 listing of the hostile folder before and after differed in nothing.

## Refusals

None.

## Counts and times

| | Files | Rows | Run time |
|---|---|---|---|
| Before (base `f0ba2c460`) | none | 0 | - |
| Deleted earlier, read for traps (`6225915e4^`) | 1 | 9 | not run |
| New at `6230f75c4` | 2, plus `csharp_join_fixtures.py` | 19 | about 0.02 s |

Runner: `python3.14 -m unittest discover -s DynaDocs.Tests/coverage/tests -p 'test_csharp_*.py'` under
`systemd-run --user --scope -p MemoryMax=4G -p MemorySwapMax=0`.
