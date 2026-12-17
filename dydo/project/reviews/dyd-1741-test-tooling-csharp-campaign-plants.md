---
area: project
type: reference
---

# DYD-3378 - C# campaign rebuild, red-check plants

The plant table of [the C# campaign rebuild record](./dyd-1741-test-tooling-csharp-campaign.md),
kept apart for size. Every row comes from one fresh run of the driver (kept out of the repository)
on the committed candidate `b9db2b258`. Each plant is an exact source edit, or two for a double
plant. The driver applies it and runs the selected rows through
`gap_check.py test --stack python -- -k <rows>` under the 8G cap. Then it restores the bytes and
asserts they match. The exact old and new text of every plant is in the driver, posted on DYD-3378.
Result is the selected rows' unittest summary. RED means at least one row failed
on its own assertion, for the reason its Job tag names. No earlier run is evidence here.

Prefixes: `C` plants `csharp_coverage.py`, `G` plants `gate_adapter.py`'s dotnet collector, `H` plants
`held_directory.py`'s POSIX side. A test that errors inside its own assertion code also counts:
C03 and C37 (no `subject.json` to read) and C04 (no `--filter` to find).

**Survivors.** Four single plants survive, and each is redundant with a second check. C14, C16 and
C18 each remove one identity comparison after instrumentation: the PDB hash, the document table,
the point multiset. All three come from the PDB, whose bytes are compared too. With that comparison
also removed, the double plants C15, C17 and C19 are red. C27 lets an ambiguous template module
through, and the module count still refuses it; the double plant C27b is red.

| Plant | In | Rows selected | Result | First failure |
|---|---|---|---|---|
| C01-showgenerated | `csharp_coverage.py` | runs_exactly_the_specified | RED: 1 in 0.716s FAILED (failures=1) | AssertionError: Lists differ: [['to[446 chars], '--assemblyFilter=^(?!(dydo\|Dyn |
| C02-filter-admits-more | `csharp_coverage.py` | runs_exactly_the_specified | RED: 1 in 0.819s FAILED (failures=1) | AssertionError: Lists differ: [['to[447 chars] '--assemblyFilter=^(?!(dydo\|Dyna |
| C03-no-verdict-arg | `csharp_coverage.py` | runs_exactly_the_specified, suite_records_its_own_exit | RED: 2 in 2.099s FAILED (failures=1, errors=2) | FileNotFoundError: [Errno 2] No such file or directory: '/tmp/tmp3p1s09bm/repo/d |
| C04-release-proofs-measured | `csharp_coverage.py` | runs_exactly_the_specified | RED: 1 in 0.910s FAILED (errors=1) | ValueError: list.index(x): x not in list |
| C05-no-treat-no-tests | `csharp_coverage.py` | runs_exactly_the_specified | RED: 1 in 0.772s FAILED (failures=1) | AssertionError: Lists differ: ['--', 'RunConfiguration.TreatNoTestsAsError=true' |
| C06-producer-in-debug | `csharp_coverage.py` | runs_exactly_the_specified | RED: 1 in 0.143s FAILED (failures=1) | AssertionError: 0 != 2 : FileNotFoundError: [Errno 2] No such file or directory: |
| C07-failed-build-ignored | `csharp_coverage.py` | failed_build | RED: 1 in 2.320s FAILED (failures=3) | AssertionError: 2 != 0 |
| C08-selected-args-accepted | `csharp_coverage.py` | selected_test_arguments | RED: 1 in 0.815s FAILED (failures=1) | AssertionError: 2 != 0 |
| C09-no-restore | `csharp_coverage.py` | restored_in_place | RED: 1 in 0.752s FAILED (failures=1) | AssertionError: 0 != 2 : ValueError: Post-campaign artifact restoration mismatch |
| C10-denominator-runs-suite | `csharp_coverage.py` | denominator | RED: 1 in 0.621s FAILED (failures=1) | AssertionError: Lists differ: [] != [['tool', 'run', 'altcover', '--', 'runner[7 |
| C11-any-module-path | `csharp_coverage.py` | original_or_its_saved_sibling | RED: 1 in 2.423s FAILED (failures=1) | AssertionError: False != True |
| C12-no-saved-alias | `csharp_coverage.py` | original_or_its_saved_sibling | RED: 1 in 1.113s FAILED (failures=1) | AssertionError: 0 != 2 : ValueError: Unknown template module alias: /tmp/tmpi0u5 |
| C13-mvid-unchecked | `csharp_coverage.py` | changes_an_identity | RED: 1 in 2.255s FAILED (failures=1) | AssertionError: 2 != 0 |
| C14-pdb-hash-unchecked | `csharp_coverage.py` | changes_an_identity | survived: 1 in 2.259s OK |  |
| C15-pdb-and-bytes-unchecked | `csharp_coverage.py` | changes_an_identity | RED: 1 in 3.465s FAILED (failures=2) | AssertionError: 2 != 0 |
| C16-documents-unchecked | `csharp_coverage.py` | changes_an_identity | survived: 1 in 1.749s OK |  |
| C17-documents-and-bytes-unchecked | `csharp_coverage.py` | changes_an_identity | RED: 1 in 2.010s FAILED (failures=1) | AssertionError: Lists differ: [] != [['tool', 'run', 'altcover', '--', 'runner[4 |
| C18-points-unchecked | `csharp_coverage.py` | changes_an_identity | survived: 1 in 2.106s OK |  |
| C19-points-and-bytes-unchecked | `csharp_coverage.py` | changes_an_identity | RED: 1 in 2.360s FAILED (failures=1) | AssertionError: Lists differ: [] != [['tool', 'run', 'altcover', '--', 'runner[4 |
| C20-source-bytes-unchecked | `csharp_coverage.py` | changes_an_identity | RED: 1 in 2.117s FAILED (failures=1) | AssertionError: Lists differ: [] != [['tool', 'run', 'altcover', '--', 'runner[4 |
| C21-tokens-compared-after-instrumenting | `csharp_coverage.py` | renumbering | RED: 1 in 0.465s FAILED (failures=1) | AssertionError: 0 != 2 : ValueError: AltCover changed portable-PDB identity: Dyn |
| C22-hex-token-accepted | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 2.786s FAILED (failures=1) | AssertionError: 2 != 0 |
| C23-duplicate-template-token | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 3.567s FAILED (failures=1) | AssertionError: 2 != 0 |
| C24-unknown-token-skipped | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 3.330s FAILED (failures=1) | AssertionError: Lists differ: [] != [['tool', 'run', 'altcover', '--', 'runner[4 |
| C25-signature-unchecked | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 2.682s FAILED (failures=1) | AssertionError: Lists differ: [] != [['tool', 'run', 'altcover', '--', 'runner[4 |
| C26-hash-unchecked | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 3.191s FAILED (failures=1) | AssertionError: 2 != 0 |
| C27-first-of-ambiguous | `csharp_coverage.py` | does_not_map_to_the_original | survived: 1 in 2.189s OK |  |
| C27b-first-of-ambiguous-and-count-unchecked | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 3.963s FAILED (failures=2) | AssertionError: 2 != 0 |
| C28-missing-module-skipped | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 2.661s FAILED (failures=1) | AssertionError: Lists differ: [] != [['tool', 'run', 'altcover', '--', 'runner[4 |
| C29-stray-module-allowed | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 3.682s FAILED (failures=1) | AssertionError: 2 != 0 |
| C30-prepare-exit-ignored | `csharp_coverage.py` | prepare_without_its_template | RED: 1 in 1.459s FAILED (failures=1) | AssertionError: 2 != 0 |
| C31-collected-map-unchecked | `csharp_coverage.py` | collected_report_that_changes | RED: 1 in 2.009s FAILED (failures=1) | AssertionError: 2 != 0 |
| C32-restored-bytes-unchecked | `csharp_coverage.py` | restoration_that_does_not | RED: 1 in 2.310s FAILED (failures=1) | AssertionError: True is not false |
| C33-restored-identity-unchecked | `csharp_coverage.py` | restoration_that_does_not | RED: 1 in 2.576s FAILED (failures=1) | AssertionError: 2 != 0 |
| C34-runner-exit-is-verdict | `csharp_coverage.py` | exit_follows_the_suite_record | RED: 2 in 2.868s FAILED (failures=4) | AssertionError: 2 != 1 :  |
| C35-unrecorded-failure-lost | `csharp_coverage.py` | exit_follows_the_suite_record | RED: 2 in 2.857s FAILED (failures=1) | AssertionError: 3 != 2 : ValueError: The suite recorded no verdict; the AltCover |
| C36-failed-collection-ignored | `csharp_coverage.py` | exit_follows_the_suite_record | RED: 2 in 3.636s FAILED (failures=1) | AssertionError: 2 != 0 :  |
| C37-subject-records-nothing | `csharp_coverage.py` | suite_records_its_own_exit | RED: 1 in 1.021s FAILED (errors=2) | FileNotFoundError: [Errno 2] No such file or directory: '/tmp/tmpvrgsff43/repo/d |
| G01-runner-exit-is-verdict | `gate_adapter.py` | DotnetRowExitTests | RED: 5 in 0.051s FAILED (failures=8) | AssertionError: Lists differ: [('functional', 1)] != [('functional', 2)] |
| G02-carried-failure-lost | `gate_adapter.py` | row_exit_follows_the_suite_record | RED: 1 in 0.029s FAILED (failures=1) | AssertionError: 1 != 2 : {'candidate': {'commit': 'c0ffee', 'dirty': False, 'sou |
| G03-failed-collection-measured | `gate_adapter.py` | row_exit_follows_the_suite_record | RED: 1 in 0.020s FAILED (failures=1) | AssertionError: 2 != 0 : {'candidate': {'commit': 'c0ffee', 'dirty': False, 'sou |
| G04-no-runner-cleanup-diagnosis | `gate_adapter.py` | identities_json_records | RED: 1 in 0.014s FAILED (failures=1) | AssertionError: 'runner_cleanup_unconfirmed' != None |
| G05-no-diagnosis | `gate_adapter.py` | identities_json_records | RED: 1 in 0.015s FAILED (failures=2) | AssertionError: 'runner_cleanup_unconfirmed' != None |
| G06-failed-suite-not-kept | `gate_adapter.py` | step_that_raises | RED: 1 in 0.014s FAILED (failures=1) | AssertionError: 1 != 2 : {'candidate': {'commit': 'c0ffee', 'dirty': False, 'sou |
| G07-test-project-noted | `gate_adapter.py` | test_project_sources | RED: 1 in 0.021s FAILED (failures=1) | AssertionError: Lists differ: [] != [{'assembly': 'P', 'collector': 'csharp-co[1 |
| G08-absent-assembly-silent | `gate_adapter.py` | did_not_measure | RED: 1 in 0.014s FAILED (failures=1) | AssertionError: Lists differ: [('P.csproj', ['src/A.cs', 'src/B.cs'])] != [] |
| G09-absent-sources-fail | `gate_adapter.py` | did_not_measure | RED: 1 in 0.022s FAILED (failures=2) | AssertionError: 0 != 2 : {'candidate': {'commit': 'c0ffee', 'dirty': False, 'sou |
| G10-windows-selection-unjudged | `gate_adapter.py` | skipped_selected_windows | RED: 2 in 0.017s FAILED (failures=1) | AssertionError: 1 != 0 : {'candidate': {'commit': 'c0ffee', 'dirty': False, 'sou |
| H01-link-followed | `held_directory.py` | between_creation_and_holding | RED: 1 in 0.003s FAILED (failures=1) | AssertionError: Lists differ: [] != ['written.json'] |
| H02-nonempty-adopted | `held_directory.py` | between_creation_and_holding | RED: 1 in 0.005s FAILED (failures=1) | AssertionError: OSError not raised |
| H03-replacement-unnoticed | `held_directory.py` | replaced_while_held | RED: 1 in 0.004s FAILED (failures=2) | AssertionError: OSError not raised |
| H04-write-by-path | `held_directory.py` | replaced_while_held, leaf_is_created_exclusively | RED: 2 in 0.007s FAILED (failures=4) | AssertionError: Lists differ: ['identities.json'] != ['identities.json', 'writte |
| H05-leaf-overwritten | `held_directory.py` | leaf_is_created_exclusively | RED: 1 in 0.004s FAILED (failures=1) | AssertionError: OSError not raised |
| H06-existing-adopted | `held_directory.py` | existing_output | RED: 1 in 0.002s FAILED (failures=1, errors=1) | FileExistsError: [Errno 17] File exists: '/tmp/tmpae_6iiry/foreign' -> '/tmp/tmp |
