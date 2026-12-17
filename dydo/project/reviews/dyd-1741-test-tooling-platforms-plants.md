---
area: project
type: reference
---

# DYD-3379 - Platform tooling rebuild, red-check plants

The plant table of [the platform tooling rebuild record](./dyd-1741-test-tooling-platforms.md), kept
apart for size. Every row comes from one fresh run of the driver (kept out of the repository) on
`bec55a71e`, the candidate. For each plant the driver:

1. checks each edit's old text occurs exactly once;
2. applies the edit;
3. runs the named rows with `python3.14 -m unittest discover -s DynaDocs.Tests/coverage/tests -p <file> -k <name>`
   under `systemd-run --user --scope -p MemoryMax=8G -p MemorySwapMax=0`;
4. keeps the raw log (`/tmp/dyd3379/results-r2/<plant>.log`);
5. restores the bytes and asserts their SHA-256.

RED means the run failed on a test failure or error, with no syntax or import failure of the planted
module. All 61 are RED. A plant's prefix names what was planted: P is `dotnet_platform.py` (and
P25 is `gate_adapter.py`'s .NET row), Q is `python_platform.py` (and Q08 is `gate_adapter.py`'s Python
row), S is `statechart_platform.py`, W is `statechart_windows_tests.py`, and B is the statechart helper's
`build.py`. B07 makes three edits, one per place the TLC pin is checked; every other plant makes one.

Notes on four first failures:
- **Q01** fails with a `TypeError`: with every point Linux-owned the Windows portion holds no module.
- **Q05** fails with a `KeyError`: the selection's missing callable is looked up anyway.
- **Q08** fails on this host because the Python suite's start needs coverage.py, which is not installed
  (DYD-3389). On a host with it, the fixture suite's start marker fails the row instead.
- **P15** fails with the count-mismatch `ValueError`: a skip only the summary counts becomes a measurement
  defect instead of failed tests.

| Plant | Planted in | Rows | Result | First failure |
|---|---|---|---|---|
| P01-dotnet-crlf-not-normalized | `dotnet_platform.py` | test_a_reviewed_selection_loads_on_both_platforms_and_from_a_crlf_checkout | RED FAILED (errors=2) | ValueError: Platform selection source drift: Services/Native.cs; review and update the sel |
| P02-dotnet-any-platform | `dotnet_platform.py` | test_an_unsupported_platform_is_refused | RED FAILED (failures=2) | AssertionError: ValueError not raised |
| P03-dotnet-missing-selection-is-none | `dotnet_platform.py` | test_a_selection_that_cannot_be_trusted_stops_the_row_before_its_campaign_starts | RED FAILED (failures=1) | AssertionError: True is not false : the campaign started |
| P04-dotnet-drift-ignored | `dotnet_platform.py` | test_a_selection_that_cannot_be_trusted_stops_the_row_before_its_campaign_starts | RED FAILED (failures=1) | AssertionError: True is not false : the campaign started |
| P05-dotnet-reason-optional | `dotnet_platform.py` | test_a_selection_that_cannot_be_trusted_stops_the_row_before_its_campaign_starts | RED FAILED (failures=1) | AssertionError: True is not false : the campaign started |
| P06-dotnet-unqualified-test | `dotnet_platform.py` | test_a_selection_that_cannot_be_trusted_stops_the_row_before_its_campaign_starts | RED FAILED (failures=1) | AssertionError: True is not false : the campaign started |
| P07-dotnet-discover-any-count | `dotnet_platform.py` | test_a_selected_windows_test_not_declared_exactly_once_in_its_class_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| P08-dotnet-discover-any-class | `dotnet_platform.py` | test_a_selected_windows_test_not_declared_exactly_once_in_its_class_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| P09-dotnet-lambda-own-owner | `dotnet_platform.py` | test_every_point_goes_to_the_platform_of_the_member_whose_emitted_body_owns_it | RED FAILED (errors=1) | ValueError: Mixed-platform source line: Services/Native.cs:4 |
| P10-dotnet-branches-linux | `dotnet_platform.py` | test_every_point_goes_to_the_platform_of_the_member_whose_emitted_body_owns_it | RED FAILED (failures=2) | AssertionError: Lists differ: ['Services/Native.cs:4:0:0:1:0'] != [] |
| P11-dotnet-methods-linux | `dotnet_platform.py` | test_every_point_goes_to_the_platform_of_the_member_whose_emitted_body_owns_it | RED FAILED (failures=3) | AssertionError: Lists differ: [4] != [] |
| P12-dotnet-selection-hash-constant | `dotnet_platform.py` | test_the_receipt_pins_the_source_and_the_selection | RED FAILED (failures=1) | AssertionError: 'e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855' == 'e3b |
| P13-dotnet-member-missing-ignored | `dotnet_platform.py` | test_a_named_member_the_compiled_sources_lack_fails_when_the_join_is_scoped | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| P14-dotnet-source-outside-skipped | `dotnet_platform.py` | test_a_named_member_the_compiled_sources_lack_fails_when_the_join_is_scoped | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| P15-dotnet-summary-skip-ok | `dotnet_platform.py` | test_a_skipped_failed_or_missing_selected_test_fails_the_windows_run | RED FAILED (errors=1) | ValueError: Windows test results hold 2 cases but the summary 3 |
| P16-dotnet-not-executed-passes | `dotnet_platform.py` | test_a_skipped_failed_or_missing_selected_test_fails_the_windows_run, test_a_declared_case_that_skipped_failed_a_row_or_never_ran_fails_the_check | RED FAILED (failures=2) | AssertionError: SelectedTestsFailed not raised |
| P17-dotnet-selected-missing-ignored | `dotnet_platform.py` | test_a_skipped_failed_or_missing_selected_test_fails_the_windows_run | RED FAILED (failures=1) | AssertionError: SelectedTestsFailed not raised |
| P18-dotnet-undeclared-runs | `dotnet_platform.py` | test_an_unselected_test_in_a_selected_run_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| P19-dotnet-count-mismatch-ok | `dotnet_platform.py` | test_an_unselected_test_in_a_selected_run_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| P20-release-missing-ignored | `dotnet_platform.py` | test_a_declared_case_that_skipped_failed_a_row_or_never_ran_fails_the_check | RED FAILED (failures=1) | AssertionError: SelectedTestsFailed not raised |
| P21-union-test-count-any | `dotnet_platform.py` | test_a_portion_that_is_not_its_platforms_share_is_a_note | RED FAILED (failures=2) | AssertionError: Lists differ: ['windows'] != [] |
| P22-union-points-unchecked | `dotnet_platform.py` | test_a_portion_that_is_not_its_platforms_share_is_a_note | RED FAILED (failures=2) | AssertionError: Lists differ: ['windows'] != [] |
| P23-union-receipt-unchecked | `dotnet_platform.py` | test_a_portion_that_is_not_its_platforms_share_is_a_note | RED FAILED (failures=1) | AssertionError: Lists differ: ['windows'] != [] |
| P24-union-denominator-runs-suite | `dotnet_platform.py` | test_two_portions_that_hold_exactly_their_platforms_points_combine | RED FAILED (failures=1) | AssertionError: Lists differ: ['linux', 'windows'] != [] |
| P25-dotnet-campaign-before-selection | `gate_adapter.py` | test_a_selection_that_cannot_be_trusted_stops_the_row_before_its_campaign_starts | RED FAILED (failures=4) | AssertionError: True is not false : the campaign started |
| Q01-native-owner-linux | `python_platform.py` | test_a_named_callable_is_windows_and_every_unnamed_point_stays_on_linux, test_a_declared_callable_and_its_nested_bodies_are_windows_and_the_rest_stays_on_linux | RED FAILED (errors=2) | TypeError: 'NoneType' object is not subscriptable |
| Q02-python-branches-linux | `python_platform.py` | test_a_named_callable_is_windows_and_every_unnamed_point_stays_on_linux | RED FAILED (failures=1) | AssertionError: Lists differ: ['9:10', '9:11'] != [] |
| Q03-module-body-unsplit | `python_platform.py` | test_the_module_body_splits_between_the_platforms_by_line | RED FAILED (failures=2) | AssertionError: Lists differ: ['1', '4'] != ['1', '4', '8'] |
| Q04-python-drift-ignored | `python_platform.py` | test_a_selection_that_does_not_match_the_sources_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| Q05-python-callable-missing-ignored | `python_platform.py` | test_a_selection_that_does_not_match_the_sources_is_refused | RED FAILED (errors=1) | KeyError: 'gone' |
| Q06-python-module-outside-ok | `python_platform.py` | test_a_selection_that_does_not_match_the_sources_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| Q07-python-any-platform | `python_platform.py` | test_a_selection_that_does_not_match_the_sources_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| Q08-python-suite-before-selection | `gate_adapter.py` | test_a_drifted_selection_stops_the_python_row_before_its_suite_starts | RED FAILED (failures=1) | AssertionError: ModuleNotFoundError("No module named 'coverage'") is not an instance of <c |
| Q09-python-crlf-not-normalized | `python_platform.py` | test_a_crlf_checkout_of_the_pinned_source_is_the_same_source | RED FAILED (errors=1) | ValueError: Platform selection source drift; review and update the selection |
| S01-statechart-nested-bodies-linux | `statechart_platform.py` | test_a_declared_callable_and_its_nested_bodies_are_windows_and_the_rest_stays_on_linux | RED FAILED (failures=1) | AssertionError: Lists differ: ['1', '2', '3'] != ['1'] |
| S02-statechart-drift-ignored | `statechart_platform.py` | test_a_map_that_does_not_match_the_measured_sources_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| S03-statechart-callable-missing-ignored | `statechart_platform.py` | test_a_map_that_does_not_match_the_measured_sources_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| S04-statechart-module-not-measured-ok | `statechart_platform.py` | test_a_map_that_does_not_match_the_measured_sources_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| S05-statechart-any-platform | `statechart_platform.py` | test_a_map_that_does_not_match_the_measured_sources_is_refused | RED FAILED (failures=1) | AssertionError: ValueError not raised |
| S06-statechart-linux-filtered | `statechart_platform.py` | test_linux_runs_the_full_package_suite | RED FAILED (failures=1) | AssertionError: Lists differ: ['--test', 'test/*.test.ts'] != ['--test', '--test-name-patt |
| S07-statechart-pattern-unanchored | `statechart_platform.py` | test_the_name_filter_matches_exactly_the_selected_names | RED FAILED (failures=1) | AssertionError: <re.Match object; span=(0, 26), match='Windows job owns its child'> is not |
| S08-statechart-all-files | `statechart_platform.py` | test_every_selected_case_passing_once_by_name_passes | RED FAILED (failures=1) | AssertionError: 0 != 1 : Could not find test/*.test.ts |
| S10-statechart-repeats-ok | `statechart_platform.py` | test_a_selected_case_that_did_not_run_once_and_pass_fails_the_run | RED FAILED (failures=1) | AssertionError: 0 == 0 |
| S11-statechart-skip-passes | `statechart_platform.py` | test_a_selected_case_that_did_not_run_once_and_pass_fails_the_run | RED FAILED (failures=1) | AssertionError: 0 == 0 |
| W01-node-failure-ignored | `statechart_windows_tests.py` | test_a_failed_node_run_or_a_missing_report_fails_the_run | RED FAILED (failures=1) | AssertionError: 0 == 0 |
| W02-no-report-passes | `statechart_windows_tests.py` | test_a_failed_node_run_or_a_missing_report_fails_the_run | RED FAILED (failures=1) | AssertionError: 0 == 0 |
| W03-runs-outside-package | `statechart_windows_tests.py` | test_every_selected_case_passing_once_by_name_passes | RED FAILED (failures=1) | AssertionError: 0 != 9 : [Errno 2] No such file or directory: '/tmp/dydo-platforms-88_xo6v |
| W04-no-tap-report | `statechart_windows_tests.py` | test_every_selected_case_passing_once_by_name_passes | RED FAILED (failures=1) | AssertionError: 0 != 1 : [Errno 2] No such file or directory: '/tmp/dydo-platforms-7zm6g4m |
| B01-builds-may-differ | `build.py` | test_two_fresh_builds_that_differ_publish_nothing | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B02-sealed-identity-ignored | `build.py` | test_a_build_unlike_the_sealed_artifact_publishes_nothing | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B03-relative-paths-ok | `build.py` | test_paths_that_are_not_absolute_disjoint_and_new_are_refused_before_javac_runs | RED FAILED (failures=4) | AssertionError: 0 == 0 : |
| B04-overlap-ok | `build.py` | test_paths_that_are_not_absolute_disjoint_and_new_are_refused_before_javac_runs | RED FAILED (failures=3) | AssertionError: 0 == 0 : |
| B05-existing-output-ok | `build.py` | test_paths_that_are_not_absolute_disjoint_and_new_are_refused_before_javac_runs | RED FAILED (failures=1) | AssertionError: False != True : whether the JDK javac ran |
| B06-source-unpinned | `build.py` | test_a_source_or_tlc_unlike_the_lock_is_refused_before_javac_runs | RED FAILED (failures=2) | AssertionError: 0 == 0 : |
| B07-tlc-unpinned | `build.py` | test_a_source_or_tlc_unlike_the_lock_is_refused_before_javac_runs | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B08-archive-unpinned | `build.py` | test_a_tampered_archive_is_refused_before_its_javac_runs | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B09-member-bytes-unchecked | `build.py` | test_an_extracted_jdk_unlike_its_archive_is_refused_before_its_javac_runs | RED FAILED (failures=2) | AssertionError: 0 == 0 : |
| B10-link-escape-unchecked | `build.py` | test_an_extracted_jdk_unlike_its_archive_is_refused_before_its_javac_runs | RED FAILED (failures=3) | AssertionError: 0 == 0 : |
| B11-extra-entries-ok | `build.py` | test_an_extracted_jdk_unlike_its_archive_is_refused_before_its_javac_runs | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
| B12-any-vendor | `build.py` | test_a_foreign_release_is_refused_before_its_javac_runs | RED FAILED (failures=2) | AssertionError: 0 == 0 : |
| B13-any-version | `build.py` | test_a_foreign_release_is_refused_before_its_javac_runs | RED FAILED (failures=1) | AssertionError: 0 == 0 : |
