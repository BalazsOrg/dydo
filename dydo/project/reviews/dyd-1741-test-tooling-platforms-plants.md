---
area: project
type: reference
---

# DYD-3379 - Platform tooling rebuild, red-check plants

The plant table of [the platform tooling rebuild record](./dyd-1741-test-tooling-platforms.md), kept
apart for size. Every row comes from one fresh run of the driver (kept out of the repository) on
`0f7fa8ec6`, the round-2 fix. For each plant the driver:

1. checks each edit's old text occurs exactly once;
2. applies the edit;
3. runs the named rows with `python3.14 -m unittest discover -s DynaDocs.Tests/coverage/tests -p <file> -k <name>`
   under `systemd-run --user --scope -p MemoryMax=8G -p MemorySwapMax=0`;
4. keeps the raw log (`/tmp/dyd3379/results-r6/<plant>.log`);
5. restores the bytes and asserts their SHA-256.

Before the plants run, the driver lists every test method of the seven files that no plant names; the list
was empty. RED means the run failed on a test failure or error, with no syntax error or test-module import
failure. All 89 are RED.

A plant's prefix names what was planted:
- P is `dotnet_platform.py`, and P25 is `gate_adapter.py`'s .NET row.
- Q is `python_platform.py`, and Q08 is `gate_adapter.py`'s Python row.
- S is `statechart_platform.py`.
- W is `statechart_windows_tests.py`.
- G is `gate_adapter.py`'s statechart coverage row.
- J is `windows_job.py`.
- B is the statechart helper's `build.py`.

B07a makes two edits, the two places that check the TLC jar's pin; every other plant makes one.

Round 0 ran 61 plants on `bec55a71e`; round 1 reruns all of them fresh, B07 split into B07a and B07b, and
adds 28 for its blockers. Round 2 reruns all 89. G02's row now holds a measurement the platform scope
accepts, so G02 fails on the row's exit (`1 != 0`), not on module inventory drift as in round 1.

Notes on first failures:
- **Q01** fails with a `TypeError`: with every point Linux-owned the Windows portion holds no module.
- **Q05** fails with a `KeyError`: the selection's missing callable is looked up anyway.
- **Q08 and Q10** fail on "the campaign made its output". A stand-in `coverage` module lets the wrongly
  started campaign reach its output folder on this host, which has no coverage.py.
- **P15** fails with the count-mismatch `ValueError`: a skip only the summary counts becomes a measurement
  defect instead of failed tests.

| Plant | Planted in | Rows | Result | First failure |
|---|---|---|---|---|
| P01-dotnet-crlf-not-normalized | `dotnet_platform.py` | test_a_reviewed_selection_loads_on_both_platforms_and_from_a_crlf_checkout | RED FAILED (errors=2) | ValueError: Platform selection source drift: Services/Native |
| P02-dotnet-any-platform | `dotnet_platform.py` | test_an_unsupported_platform_is_refused | RED FAILED (failures=2) | AssertionError: ValueError not raised |
| P03-dotnet-missing-selection-is-none | `dotnet_platform.py` | test_a_selection_that_cannot_be_trusted_stops_the_row_before_its_campaign_starts | RED FAILED (failures=1) | AssertionError: True is not false : the campaign started |
| P04-dotnet-drift-ignored | `dotnet_platform.py` | test_a_selection_that_cannot_be_trusted_stops_the_row_before_its_campaign_starts | RED FAILED (failures=1) | AssertionError: True is not false : the campaign started |
| P05-dotnet-reason-optional | `dotnet_platform.py` | test_a_selection_that_cannot_be_trusted_stops_the_row_before_its_campaign_starts | RED FAILED (failures=1) | AssertionError: True is not false : the campaign started |
| P06-dotnet-unqualified-test | `dotnet_platform.py` | test_a_selection_that_cannot_be_trusted_stops_the_row_before_its_campaign_starts | RED FAILED (failures=1) | AssertionError: True is not false : the campaign started |
| P07-dotnet-discover-any-count | `dotnet_platform.py` | test_a_selected_windows_test_not_declared_exactly_once_in_its_class_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| P08-dotnet-discover-any-class | `dotnet_platform.py` | test_a_selected_windows_test_not_declared_exactly_once_in_its_class_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| P09-dotnet-lambda-own-owner | `dotnet_platform.py` | test_every_point_goes_to_the_platform_of_the_member_whose_emitted_body_owns_it | RED FAILED (errors=1) | ValueError: Mixed-platform source line: Services/Native.cs:4 |
| P10-dotnet-branches-linux | `dotnet_platform.py` | test_every_point_goes_to_the_platform_of_the_member_whose_emitted_body_owns_it | RED FAILED (failures=3) | AssertionError: Lists differ: ['Services/Native.cs:4:0:0:1:0 |
| P11-dotnet-methods-linux | `dotnet_platform.py` | test_every_point_goes_to_the_platform_of_the_member_whose_emitted_body_owns_it | RED FAILED (failures=3) | AssertionError: Lists differ: [4] != [] |
| P12-dotnet-selection-hash-constant | `dotnet_platform.py` | test_the_receipt_pins_the_source_and_the_selection | RED FAILED (failures=1) | AssertionError: 'e3b0c44298fc1c149afbf4c8996fb92427ae41e4649 |
| P13-dotnet-member-missing-ignored | `dotnet_platform.py` | test_a_named_member_the_compiled_sources_lack_fails_when_the_join_is_scoped | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| P14-dotnet-source-outside-skipped | `dotnet_platform.py` | test_a_named_member_the_compiled_sources_lack_fails_when_the_join_is_scoped | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| P15-dotnet-summary-skip-ok | `dotnet_platform.py` | test_a_skipped_failed_or_missing_selected_test_fails_the_windows_run | RED FAILED (errors=1) | ValueError: Windows test results hold 2 cases but the summar |
| P16-dotnet-not-executed-passes | `dotnet_platform.py` | test_a_skipped_failed_or_missing_selected_test_fails_the_windows_run, test_a_declared_case_that_skipped_failed_a_row_or_never_ran_fails_the_check | RED FAILED (failures=2) | AssertionError: SelectedTestsFailed not raised |
| P17-dotnet-selected-missing-ignored | `dotnet_platform.py` | test_a_skipped_failed_or_missing_selected_test_fails_the_windows_run | RED FAILED (failures=1) | AssertionError: SelectedTestsFailed not raised |
| P18-dotnet-undeclared-runs | `dotnet_platform.py` | test_an_unselected_test_in_a_selected_run_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| P19-dotnet-count-mismatch-ok | `dotnet_platform.py` | test_an_unselected_test_in_a_selected_run_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| P20-release-missing-ignored | `dotnet_platform.py` | test_a_declared_case_that_skipped_failed_a_row_or_never_ran_fails_the_check | RED FAILED (failures=1) | AssertionError: SelectedTestsFailed not raised |
| P21-union-test-count-any | `dotnet_platform.py` | test_a_portion_that_is_not_its_platforms_share_is_a_note | RED FAILED (failures=2) | AssertionError: Lists differ: ['windows'] != [] |
| P22-union-points-unchecked | `dotnet_platform.py` | test_a_portion_that_is_not_its_platforms_share_is_a_note | RED FAILED (failures=3) | AssertionError: Lists differ: ['windows'] != [] |
| P23-union-receipt-unchecked | `dotnet_platform.py` | test_a_receipt_unlike_the_rebuilt_one_is_a_note | RED FAILED (failures=4) | AssertionError: Lists differ: ['windows'] != [] |
| P24-union-denominator-runs-suite | `dotnet_platform.py` | test_two_portions_that_hold_exactly_their_platforms_points_combine | RED FAILED (failures=1) | AssertionError: Lists differ: ['linux', 'windows'] != [] |
| P25-dotnet-campaign-before-selection | `gate_adapter.py` | test_a_selection_that_cannot_be_trusted_stops_the_row_before_its_campaign_starts | RED FAILED (failures=4) | AssertionError: True is not false : the campaign started |
| Q01-native-owner-linux | `python_platform.py` | test_a_named_callable_is_windows_and_every_unnamed_point_stays_on_linux, test_a_declared_callable_and_its_nested_bodies_are_windows_and_the_rest_stays_on_linux | RED FAILED (errors=2) | TypeError: 'NoneType' object is not subscriptable |
| Q02-python-branches-linux | `python_platform.py` | test_a_named_callable_is_windows_and_every_unnamed_point_stays_on_linux | RED FAILED (failures=1) | AssertionError: Lists differ: ['9:10', '9:11'] != [] |
| Q03-module-body-unsplit | `python_platform.py` | test_the_module_body_splits_between_the_platforms_by_line | RED FAILED (failures=2) | AssertionError: Lists differ: ['1', '4'] != ['1', '4', '8'] |
| Q04-python-drift-ignored | `python_platform.py` | test_a_selection_that_does_not_match_the_sources_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| Q05-python-callable-missing-ignored | `python_platform.py` | test_a_selection_that_does_not_match_the_sources_is_refused | RED FAILED (errors=1) | KeyError: 'gone' |
| Q06-python-module-outside-ok | `python_platform.py` | test_a_selection_that_does_not_match_the_sources_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| Q07-python-any-platform | `python_platform.py` | test_a_selection_that_does_not_match_the_sources_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| Q08-python-suite-before-selection | `gate_adapter.py` | test_a_missing_or_drifted_selection_stops_the_python_row_before_its_campaign_starts | RED FAILED (failures=3) | Error in sitecustomize; set PYTHONVERBOSE for traceback: |
| Q09-python-crlf-not-normalized | `python_platform.py` | test_a_crlf_checkout_of_the_pinned_source_is_the_same_source | RED FAILED (errors=1) | ValueError: Platform selection source drift; review and upda |
| S01-statechart-nested-bodies-linux | `statechart_platform.py` | test_a_declared_callable_and_its_nested_bodies_are_windows_and_the_rest_stays_on_linux | RED FAILED (failures=1) | AssertionError: Lists differ: ['1', '2', '3'] != ['1'] |
| S02-statechart-drift-ignored | `statechart_platform.py` | test_a_map_that_does_not_match_the_measured_sources_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| S03-statechart-callable-missing-ignored | `statechart_platform.py` | test_a_map_that_does_not_match_the_measured_sources_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| S04-statechart-module-not-measured-ok | `statechart_platform.py` | test_a_map_that_does_not_match_the_measured_sources_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| S05-statechart-any-platform | `statechart_platform.py` | test_a_map_that_does_not_match_the_measured_sources_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| S06-statechart-linux-filtered | `statechart_platform.py` | test_linux_runs_the_full_package_suite | RED FAILED (failures=1) | AssertionError: Lists differ: ['--test', 'test/*.test.ts'] ! |
| S07-statechart-pattern-unanchored | `statechart_platform.py` | test_the_name_filter_matches_exactly_the_selected_names | RED FAILED (failures=1) | AssertionError: <re.Match object; span=(0, 35), match='Windo |
| S08-statechart-all-files | `statechart_platform.py` | test_every_selected_case_passing_once_by_name_passes | RED FAILED (failures=1) | AssertionError: 0 != 1 : Could not find test/*.test.ts |
| S10-statechart-repeats-ok | `statechart_platform.py` | test_a_selected_case_that_did_not_run_once_and_pass_fails_the_run | RED FAILED (failures=1) | AssertionError: 0 == 0 |
| S11-statechart-skip-passes | `statechart_platform.py` | test_a_selected_case_that_did_not_run_once_and_pass_fails_the_run | RED FAILED (failures=1) | AssertionError: 0 == 0 |
| W01-node-failure-ignored | `statechart_windows_tests.py` | test_a_failed_node_run_or_a_missing_report_fails_the_run | RED FAILED (failures=1) | AssertionError: 0 == 0 |
| W02-no-report-passes | `statechart_windows_tests.py` | test_a_failed_node_run_or_a_missing_report_fails_the_run | RED FAILED (failures=1) | AssertionError: 0 == 0 |
| W03-runs-outside-package | `statechart_windows_tests.py` | test_every_selected_case_passing_once_by_name_passes | RED FAILED (failures=1) | AssertionError: 0 != 9 : [Errno 2] No such file or directory |
| W04-no-tap-report | `statechart_windows_tests.py` | test_every_selected_case_passing_once_by_name_passes | RED FAILED (failures=1) | AssertionError: 0 != 1 : [Errno 2] No such file or directory |
| B01-builds-may-differ | `build.py` | test_two_fresh_builds_that_differ_publish_nothing | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B02-sealed-identity-ignored | `build.py` | test_a_build_unlike_the_sealed_artifact_publishes_nothing | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B03-relative-paths-ok | `build.py` | test_paths_that_are_not_absolute_disjoint_and_new_are_refused_before_javac_runs | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B04-overlap-ok | `build.py` | test_paths_that_are_not_absolute_disjoint_and_new_are_refused_before_javac_runs | RED FAILED (failures=2) | AssertionError: 0 == 0 : |
| B05-existing-output-ok | `build.py` | test_paths_that_are_not_absolute_disjoint_and_new_are_refused_before_javac_runs | RED FAILED (failures=1) | AssertionError: False != True : whether the JDK javac ran |
| B06-source-unpinned | `build.py` | test_a_source_or_tlc_unlike_the_lock_is_refused_before_javac_runs | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B07a-tlc-jar-unpinned | `build.py` | test_a_source_or_tlc_unlike_the_lock_is_refused_before_javac_runs | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B07b-tlc-members-unpinned | `build.py` | test_a_source_or_tlc_unlike_the_lock_is_refused_before_javac_runs | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B08-archive-unpinned | `build.py` | test_a_tampered_archive_is_refused_before_its_javac_runs | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B09-member-bytes-unchecked | `build.py` | test_an_extracted_jdk_unlike_its_archive_is_refused_before_its_javac_runs | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B10-link-escape-unchecked | `build.py` | test_an_extracted_jdk_unlike_its_archive_is_refused_before_its_javac_runs | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B11-extra-entries-ok | `build.py` | test_an_extracted_jdk_unlike_its_archive_is_refused_before_its_javac_runs | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B12-any-vendor | `build.py` | test_a_foreign_release_is_refused_before_its_javac_runs | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B13-any-version | `build.py` | test_a_foreign_release_is_refused_before_its_javac_runs | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B14-receipt-digest-wrong | `build.py` | test_a_verified_build_publishes_one_helper_jar_and_its_receipt | RED FAILED (failures=1) | AssertionError: 'ff0bc26fa5d459879b507c53acf453c8b67f97f6a4f |
| B15-sealed-match-refused | `build.py` | test_a_build_matching_the_sealed_artifact_publishes_it | RED FAILED (failures=1) | AssertionError: 0 != 1 : Traceback (most recent call last): |
| B16-javac-one-source | `build.py` | test_a_verified_build_publishes_one_helper_jar_and_its_receipt | RED FAILED (failures=1) | AssertionError: 0 != 1 : Traceback (most recent call last): |
| P26-union-callables-unchecked | `dotnet_platform.py` | test_a_portion_that_is_not_its_platforms_share_is_a_note | RED FAILED (failures=1) | AssertionError: Lists differ: ['windows'] != [] |
| P27-union-source-hash-unchecked | `dotnet_platform.py` | test_a_receipt_unlike_the_rebuilt_one_is_a_note | RED FAILED (failures=1) | AssertionError: Lists differ: ['windows'] != [] |
| P28-union-owners-unchecked | `dotnet_platform.py` | test_a_receipt_unlike_the_rebuilt_one_is_a_note | RED FAILED (failures=2) | AssertionError: Lists differ: ['windows'] != [] |
| P29-dotnet-discover-any-namespace | `dotnet_platform.py` | test_each_selected_windows_test_is_found_where_it_is_declared_once | RED FAILED (errors=1) | ValueError: Windows test is not declared exactly once: DynaD |
| P30-dotnet-selected-count-zero | `dotnet_platform.py` | test_a_selected_run_where_every_selected_test_passed_counts_them | RED FAILED (failures=1) | AssertionError: Tuples differ: (2, 2) != (0, 2) |
| P31-release-judges-every-test | `dotnet_platform.py` | test_a_whole_suite_run_where_every_declared_case_passed_is_accepted | RED FAILED (errors=1) |  |
| P32-union-rebuild-failure-crashes | `dotnet_platform.py` | test_a_denominator_that_cannot_be_rebuilt_is_a_note | RED FAILED (failures=1) | AssertionError: 0 != 1 : Traceback (most recent call last): |
| P33-union-partition-uncompared | `dotnet_platform.py` | test_a_portion_whose_denominator_differs_from_the_rebuilt_one_is_a_note | RED FAILED (failures=1) | AssertionError: Lists differ: ['linux', 'windows'] != [] |
| Q10-python-missing-map-neutral | `python_platform.py` | test_a_missing_or_drifted_selection_stops_the_python_row_before_its_campaign_starts | RED FAILED (failures=1) | Error in sitecustomize; set PYTHONVERBOSE for traceback: |
| Q11-python-selection-hash-constant | `python_platform.py` | test_the_receipt_holds_every_source_hash_the_selection_hash_and_every_points_owner | RED FAILED (failures=1) | AssertionError: '2d711642b726b04401627ca9fbac32f5c8530fb1903 |
| Q12-python-bodies-unowned | `python_platform.py` | test_the_receipt_holds_every_source_hash_the_selection_hash_and_every_points_owner | RED FAILED (errors=1) | KeyError: '<module>:1' |
| Q13-callables-all-linux | `python_platform.py` | test_the_receipt_holds_every_source_hash_the_selection_hash_and_every_points_owner, test_the_receipt_pins_every_source_and_every_points_owner | RED FAILED (failures=2) | AssertionError: {'sha[21 chars]ative_only:8': ['windows'], ' |
| S12-statechart-names-unescaped | `statechart_platform.py` | test_the_name_filter_matches_exactly_the_selected_names | RED FAILED (failures=1) | AssertionError: Regex didn't match: '^(?:Windows job (native |
| S13-statechart-selection-hash-constant | `statechart_platform.py` | test_the_receipt_pins_every_source_and_every_points_owner | RED FAILED (failures=1) | AssertionError: '2d711642b726b04401627ca9fbac32f5c8530fb1903 |
| W05-run-instrumented | `statechart_windows_tests.py` | test_the_selected_run_is_an_uninstrumented_test_run | RED FAILED (failures=1) | AssertionError: Lists differ: [] != ['--experimental-test-co |
| W06-test-switch-dropped | `statechart_platform.py` | test_the_selected_run_is_an_uninstrumented_test_run | RED FAILED (failures=1) | AssertionError: 0 != 1 |
| G02-skipped-windows-case-passes | `gate_adapter.py` | test_a_selected_windows_case_that_skipped_fails_the_row_by_name | RED FAILED (failures=1) | AssertionError: 1 != 0 |
| G03-pointless-module-unnoted | `gate_adapter.py` | test_a_module_with_a_callable_and_no_measured_line_is_noted_though_the_scope_drops_it | RED FAILED (failures=1) | AssertionError: Lists differ: [('s/b.ts', 'no-points')] != [ |
| J01-owner-keys-unchecked | `windows_job.py` | test_a_request_whose_configuration_does_not_verify_is_refused_for_it | RED FAILED (failures=3) | AssertionError: 'Owner requires Windows CPython 3.14' == 'Ow |
| J02-owner-version-type-unchecked | `windows_job.py` | test_a_request_whose_configuration_does_not_verify_is_refused_for_it | RED FAILED (failures=2) | AssertionError: 'Owner requires Windows CPython 3.14' == 'Ow |
| J03-owner-version-value-unchecked | `windows_job.py` | test_a_request_whose_configuration_does_not_verify_is_refused_for_it | RED FAILED (failures=2) | AssertionError: 'Owner requires Windows CPython 3.14' == 'Ow |
| J04-owner-digest-unchecked | `windows_job.py` | test_a_request_whose_configuration_does_not_verify_is_refused_for_it | RED FAILED (failures=3) | AssertionError: 'Owner requires Windows CPython 3.14' == 'Ow |
| J05-owner-request-unhashed | `windows_job.py` | test_an_intact_request_passes_its_configuration_checks_and_is_refused_off_windows | RED FAILED (failures=1) | AssertionError: 'Invalid owner configuration' == 'Invalid ow |
| J06-owner-refusal-exits-0 | `windows_job.py` | test_a_request_that_is_not_an_object_and_a_preflight_off_windows_exit_2 | RED FAILED (failures=1) | AssertionError: 2 != 0 : {"complete": false, "failure_catego |
