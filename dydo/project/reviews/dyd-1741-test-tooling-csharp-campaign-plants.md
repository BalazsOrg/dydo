---
area: project
type: reference
---

# DYD-3378 - C# campaign rebuild, red-check plants

The plant table of [the C# campaign rebuild record](./dyd-1741-test-tooling-csharp-campaign.md),
kept apart for size. Every row comes from one fresh run of the round-3 driver (kept out of the
repository) on `e72a84ce9`, the round-2 fix's candidate. Each plant is an exact source edit, or up to
three for a combined plant. The driver applies it, runs the selected rows through
`gap_check.py test --stack python -- -k <rows>` under the 8G cap, restores the bytes and asserts they
match. The exact old and new text of every plant is in the drivers posted on DYD-3378. The result
is the selected rows' unittest summary. RED means at least one row failed on its own assertion, for
the reason its Job tag names. No earlier run is evidence here.

Prefixes: `C` plants `csharp_coverage.py`; `G` plants `gate_adapter.py`'s dotnet collector; `H`
plants `held_directory.py`'s POSIX side; and `F` plants the campaign fixture's launcher, where round
2's launcher findings were. A test that errors inside its own code also counts:
- C03 and C37: there is no `subject.json` to read;
- C04: there is no `--filter` to find;
- C40: the joined module is missing;
- H09: the nested file was never copied;
- F01: the fixture's own setup refuses a stub the shell cannot parse.

C38 to C45, G11 to G14 and H07 to H10 are round 1's counterexamples
([DYD-3411](https://linear.app/bodnar-balazs/issue/DYD-3411)). C46, C47 and F01 to F03 are round 2's
([DYD-3423](https://linear.app/bodnar-balazs/issue/DYD-3423)). All of them were planted as proposed.
C44 goes red as a same-name conflict: the unrestored PDB makes the two copies of `dydo` differ.
After the F01 run, no `INJECTED` file existed anywhere under the checkout or `/tmp`.

**Survivors.** Four single plants survive, each redundant with a check no input gets past alone:
- **C14** removes the PDB-hash comparison; the PDB byte comparison still catches the change.
- **C16 and C18** remove the document-table and point comparisons. The fake changes either one by
  rewriting the PDB, so the PDB hash still catches it.
- **C27** lets an ambiguous template module through, and the module count still refuses it.

The combined plants are red, each on its own row: C15 (PDB hash and bytes); C17 and C19 (the
comparison, the PDB hash and bytes); and C27b.

| Plant | In | Rows selected | Result | First failure |
|---|---|---|---|---|
| C01-showgenerated | `csharp_coverage.py` | runs_exactly_the_specified | RED: 1 in 1.072s FAILED (failures=1) | AssertionError: Lists differ: [['to[446 chars], '--assemblyFilter=^(?!(dydo\|Dyn |
| C02-filter-admits-more | `csharp_coverage.py` | runs_exactly_the_specified | RED: 1 in 1.038s FAILED (failures=1) | AssertionError: Lists differ: [['to[447 chars] '--assemblyFilter=^(?!(dydo\|Dyna |
| C03-no-verdict-arg | `csharp_coverage.py` | runs_exactly_the_specified, suite_records_its_own_exit | RED: 2 in 2.258s FAILED (failures=1, errors=2) | FileNotFoundError: [Errno 2] No such file or directory: '/tmp/tmpxpp7kkt2/repo/d |
| C04-release-proofs-measured | `csharp_coverage.py` | runs_exactly_the_specified | RED: 1 in 1.054s FAILED (failures=1) | AssertionError: '--filter' not found in ['test', 'DynaDocs.sln', '-c', 'Debug',  |
| C05-no-treat-no-tests | `csharp_coverage.py` | runs_exactly_the_specified | RED: 1 in 1.041s FAILED (failures=1) | AssertionError: Lists differ: ['--', 'RunConfiguration.TreatNoTestsAsError=true' |
| C06-producer-in-debug | `csharp_coverage.py` | runs_exactly_the_specified | RED: 1 in 0.194s FAILED (failures=1) | AssertionError: 0 != 2 : FileNotFoundError: [Errno 2] No such file or directory: |
| C07-failed-build-ignored | `csharp_coverage.py` | failed_build | RED: 1 in 3.000s FAILED (failures=3) | AssertionError: 2 != 0 |
| C08-selected-args-accepted | `csharp_coverage.py` | selected_test_arguments | RED: 1 in 0.947s FAILED (failures=1) | AssertionError: 2 != 0 |
| C09-no-restore | `csharp_coverage.py` | restored_in_place | RED: 1 in 1.768s FAILED (failures=2) | AssertionError: 0 != 2 : ValueError: Post-campaign artifact restoration mismatch |
| C10-denominator-runs-suite | `csharp_coverage.py` | denominator | RED: 1 in 0.997s FAILED (failures=1) | AssertionError: Lists differ: [] != [['tool', 'run', 'altcover', '--', 'runner[7 |
| C38-producer-from-another-folder | `csharp_coverage.py` | runs_exactly_the_specified | RED: 1 in 0.288s FAILED (failures=1) | AssertionError: 0 != 2 : ValueError: Assembly identity failed for /tmp/tmp2xrd65 |
| C39-project-by-basename | `csharp_coverage.py` | runs_exactly_the_specified | RED: 1 in 0.314s FAILED (failures=1) | AssertionError: 0 != 2 : ValueError: Assembly identity failed for /tmp/tmpcciy58 |
| C40-join-emptied | `csharp_coverage.py` | maintained_method_is_measured, visited_maintained_point, denominator | RED: 3 in 3.416s FAILED (failures=2, errors=2) | KeyError: 'src/A.cs' |
| C41-instrumented-identity-joined | `csharp_coverage.py` | maintained_method_is_measured | RED: 1 in 1.482s FAILED (failures=2) | AssertionError: 0 != 2 : ValueError: Original template module hash mismatch |
| C11-any-module-path | `csharp_coverage.py` | original_or_its_saved_sibling | RED: 1 in 3.124s FAILED (failures=1) | AssertionError: False != True |
| C12-no-saved-alias | `csharp_coverage.py` | original_or_its_saved_sibling | RED: 1 in 1.850s FAILED (failures=1) | AssertionError: 0 != 2 : ValueError: Unknown template module alias: /tmp/tmp68h7 |
| C13-mvid-unchecked | `csharp_coverage.py` | changed_mvid | RED: 1 in 1.001s FAILED (failures=1) | AssertionError: 2 != 0 |
| C14-pdb-hash-unchecked | `csharp_coverage.py` | changed_pdb_bytes | survived: 1 in 0.567s OK |  |
| C15-pdb-hash-and-bytes-unchecked | `csharp_coverage.py` | changed_pdb_bytes | RED: 1 in 1.004s FAILED (failures=1) | AssertionError: 2 != 0 |
| C16-documents-unchecked | `csharp_coverage.py` | changed_document_table | survived: 1 in 0.558s OK |  |
| C17-documents-pdb-hash-and-bytes-unchecked | `csharp_coverage.py` | changed_document_table | RED: 1 in 0.983s FAILED (failures=1) | AssertionError: 2 != 0 |
| C18-points-unchecked | `csharp_coverage.py` | changed_point | survived: 1 in 0.618s OK |  |
| C19-points-pdb-hash-and-bytes-unchecked | `csharp_coverage.py` | changed_point | RED: 1 in 1.004s FAILED (failures=1) | AssertionError: 2 != 0 |
| C20-source-bytes-unchecked | `csharp_coverage.py` | changed_maintained_source | RED: 1 in 0.948s FAILED (failures=1) | AssertionError: Lists differ: [] != [['tool', 'run', 'altcover', '--', 'runner[4 |
| C21-tokens-compared-after-instrumenting | `csharp_coverage.py` | maintained_method_is_measured | RED: 1 in 1.503s FAILED (failures=1) | AssertionError: 0 != 2 : ValueError: AltCover changed portable-PDB identity: Dyn |
| C42-conflicting-copies-allowed | `csharp_coverage.py` | two_copies_of_one_assembly | RED: 1 in 0.380s FAILED (failures=1) | AssertionError: Lists differ: [] != [['tool', 'run', 'altcover', '--', '--inpu[4 |
| C22-hex-token-accepted | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 3.660s FAILED (failures=1) | AssertionError: 2 != 0 |
| C23-duplicate-template-token | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 3.742s FAILED (failures=1) | AssertionError: 2 != 0 |
| C24-unknown-token-skipped | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 3.521s FAILED (failures=1) | AssertionError: Lists differ: [] != [['tool', 'run', 'altcover', '--', 'runner[4 |
| C25-signature-unchecked | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 3.560s FAILED (failures=1) | AssertionError: Lists differ: [] != [['tool', 'run', 'altcover', '--', 'runner[4 |
| C26-hash-unchecked | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 3.738s FAILED (failures=1) | AssertionError: 2 != 0 |
| C27-first-of-ambiguous | `csharp_coverage.py` | does_not_map_to_the_original | survived: 1 in 3.116s OK |  |
| C27b-first-of-ambiguous-and-count-unchecked | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 4.249s FAILED (failures=2) | AssertionError: 2 != 0 |
| C28-missing-module-skipped | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 3.476s FAILED (failures=1) | AssertionError: Lists differ: [] != [['tool', 'run', 'altcover', '--', 'runner[4 |
| C29-stray-module-allowed | `csharp_coverage.py` | does_not_map_to_the_original | RED: 1 in 3.664s FAILED (failures=1) | AssertionError: 2 != 0 |
| C30-prepare-exit-ignored | `csharp_coverage.py` | prepare_without_its_template | RED: 1 in 1.346s FAILED (failures=1) | AssertionError: 2 != 0 |
| C31-collected-map-unchecked | `csharp_coverage.py` | collected_report_that_changes | RED: 1 in 2.240s FAILED (failures=1) | AssertionError: 2 != 0 |
| C32-restored-bytes-unchecked | `csharp_coverage.py` | restored_bytes_that_differ | RED: 1 in 1.701s FAILED (failures=1) | AssertionError: True is not false |
| C33-restored-identity-unchecked | `csharp_coverage.py` | restored_identity_that_differs | RED: 1 in 4.728s FAILED (failures=5) | AssertionError: 2 != 0 |
| C43-restored-identity-is-only-the-mvid | `csharp_coverage.py` | restored_identity_that_differs | RED: 1 in 4.712s FAILED (failures=4) | AssertionError: 2 != 0 |
| C44-restored-pdb-not-copied | `csharp_coverage.py` | restored_in_place | RED: 1 in 1.725s FAILED (failures=1) | AssertionError: 0 != 2 : ValueError: Conflicting same-name assembly identity: dy |
| C34-runner-exit-is-verdict | `csharp_coverage.py` | exit_follows_the_suite_record | RED: 2 in 5.276s FAILED (failures=5) | AssertionError: 1 != 0 :  |
| C35-unrecorded-failure-lost | `csharp_coverage.py` | exit_follows_the_suite_record | RED: 2 in 4.669s FAILED (failures=1) | AssertionError: 3 != 2 : ValueError: The suite recorded no verdict; the AltCover |
| C36-failed-collection-ignored | `csharp_coverage.py` | exit_follows_the_suite_record | RED: 2 in 4.959s FAILED (failures=1) | AssertionError: 2 != 0 :  |
| C37-subject-records-nothing | `csharp_coverage.py` | suite_records_its_own_exit | RED: 1 in 1.225s FAILED (errors=2) | FileNotFoundError: [Errno 2] No such file or directory: '/tmp/tmpvest91lc/repo/d |
| C45-passing-runner-masks-failed-tests | `csharp_coverage.py` | campaign_exit_follows_the_suite_record | RED: 1 in 4.493s FAILED (failures=1) | AssertionError: 1 != 0 :  |
| G01-runner-exit-is-verdict | `gate_adapter.py` | DotnetRowExitTests | RED: 5 in 0.033s FAILED (failures=10) | AssertionError: Lists differ: [('functional', 1)] != [('functional', 2)] |
| G02-carried-failure-lost | `gate_adapter.py` | row_exit_follows_the_suite_record | RED: 1 in 0.020s FAILED (failures=1) | AssertionError: 1 != 2 : {'candidate': {'commit': 'c0ffee', 'dirty': False, 'sou |
| G03-failed-collection-measured | `gate_adapter.py` | row_exit_follows_the_suite_record | RED: 1 in 0.020s FAILED (failures=1) | AssertionError: 2 != 0 : {'candidate': {'commit': 'c0ffee', 'dirty': False, 'sou |
| G04-no-runner-cleanup-diagnosis | `gate_adapter.py` | identities_json_records | RED: 1 in 0.016s FAILED (failures=1) | AssertionError: 'runner_cleanup_unconfirmed' != None |
| G05-no-diagnosis | `gate_adapter.py` | identities_json_records | RED: 1 in 0.020s FAILED (failures=4) | AssertionError: 'runner_cleanup_unconfirmed' != None |
| G06-failed-suite-not-kept | `gate_adapter.py` | step_that_raises | RED: 1 in 0.013s FAILED (failures=1) | AssertionError: 1 != 2 : {'candidate': {'commit': 'c0ffee', 'dirty': False, 'sou |
| G07-test-project-noted | `gate_adapter.py` | test_project_sources | RED: 1 in 0.012s FAILED (failures=1) | AssertionError: Lists differ: [] != [{'assembly': 'P', 'collector': 'csharp-co[1 |
| G08-absent-assembly-silent | `gate_adapter.py` | did_not_measure | RED: 1 in 0.014s FAILED (failures=1) | AssertionError: Lists differ: [('absent-from-campaign', 'P.csproj', ['src/A.cs', |
| G09-absent-sources-fail | `gate_adapter.py` | did_not_measure | RED: 1 in 0.014s FAILED (failures=2) | AssertionError: 0 != 2 : {'candidate': {'commit': 'c0ffee', 'dirty': False, 'sou |
| G10-windows-selection-unjudged | `gate_adapter.py` | skipped_selected_windows | RED: 2 in 0.013s FAILED (failures=1) | AssertionError: 1 != 0 : {'candidate': {'commit': 'c0ffee', 'dirty': False, 'sou |
| G11-passing-runner-masks-failed-tests | `gate_adapter.py` | row_exit_follows_the_suite_record | RED: 1 in 0.020s FAILED (failures=1) | AssertionError: 1 != 0 : {'candidate': {'commit': 'c0ffee', 'dirty': False, 'sou |
| G12-status-2-is-runner-cleanup | `gate_adapter.py` | identities_json_records | RED: 1 in 0.016s FAILED (failures=1) | AssertionError: None != 'runner_cleanup_unconfirmed' |
| G13-unavailability-unsaid | `gate_adapter.py` | identities_json_records | RED: 1 in 0.016s FAILED (failures=1) | AssertionError: True != None |
| G14-note-kind-changed | `gate_adapter.py` | did_not_measure | RED: 1 in 0.015s FAILED (failures=2) | AssertionError: Lists differ: [('absent-from-campaign', 'P.csproj', ['src/B.cs'] |
| H01-link-followed | `held_directory.py` | between_creation_and_holding | RED: 1 in 0.005s FAILED (failures=1) | AssertionError: Lists differ: [] != ['written.json'] |
| H02-nonempty-adopted | `held_directory.py` | between_creation_and_holding | RED: 1 in 0.004s FAILED (failures=1) | AssertionError: OSError not raised |
| H03-replacement-unnoticed | `held_directory.py` | replaced_while_held, copied_after_replacement | RED: 2 in 0.006s FAILED (failures=4) | AssertionError: OSError not raised |
| H04-write-by-path | `held_directory.py` | replaced_while_held, leaf_is_created_exclusively | RED: 2 in 0.014s FAILED (failures=4) | AssertionError: Lists differ: ['identities.json'] != ['identities.json', 'writte |
| H05-leaf-overwritten | `held_directory.py` | leaf_is_created_exclusively | RED: 1 in 0.012s FAILED (failures=1) | AssertionError: OSError not raised |
| H06-existing-adopted | `held_directory.py` | existing_output | RED: 1 in 0.004s FAILED (failures=1, errors=1) | FileExistsError: [Errno 17] File exists: '/tmp/tmp5u3f6ixl/foreign' -> '/tmp/tmp |
| H07-tree-copied-by-path | `held_directory.py` | copied_after_replacement | RED: 1 in 0.005s FAILED (failures=2) | AssertionError: Lists differ: ['identities.json'] != ['identities.json', 'raw'] |
| H08-subtree-copied-by-path | `held_directory.py` | copied_after_replacement | RED: 1 in 0.005s FAILED (failures=2) | AssertionError: Lists differ: ['identities.json'] != ['identities.json', 'raw'] |
| H09-subtrees-skipped | `held_directory.py` | receives_its_files_and_trees | RED: 1 in 0.004s FAILED (errors=1) | FileNotFoundError: [Errno 2] No such file or directory: '/tmp/tmppgeige4c/out/pu |
| H10-file-written-empty | `held_directory.py` | receives_its_files_and_trees | RED: 1 in 0.006s FAILED (failures=1) | AssertionError: '{}' != '' |
| C46-post-identity-published-without-methods | `csharp_coverage.py` | restored_campaign_reports | RED: 1 in 1.082s FAILED (failures=1) | AssertionError: {('Dy[377 chars]s': [{'identity': 'System.Void DynaDocs.Tests.[1 |
| C47-both-identities-published-without-method-details | `csharp_coverage.py` | restored_campaign_reports | RED: 1 in 0.989s FAILED (failures=2) | AssertionError: 'System.Void dydo.A::G()' != '' |
| F01-stub-embeds-paths-as-shell-source | `tests/csharp_campaign_fixture.py` | quotes_and_shell_syntax | RED: 1 in 0.007s FAILED (errors=1) | RuntimeError: the fake dotnet at /tmp/tmp6k78tqs8/O'Brien $(touch INJECTED)/tmpb |
| F02-system-dotnet-reachable | `tests/csharp_campaign_fixture.py` | scratch_folder_or_nowhere | RED: 1 in 0.050s FAILED (failures=1) | AssertionError: Lists differ: ['/tmp/tmp8izf9e5s/bin'] != ['/tmp/tmp8izf9e5s/bin |
| F03-unrunnable-stub-accepted | `tests/csharp_campaign_fixture.py` | refuses_a_stub_that_cannot_run | RED: 1 in 0.003s FAILED (failures=1) | AssertionError: RuntimeError not raised |
