---
area: project
type: reference
---

# DYD-3376 - Plants: method and per-test index

The red-check record of [the facade and runner rebuild](./dyd-1741-test-tooling-facade.md). It was
re-recorded in round 1's Hop C (B10, [DYD-3413](https://linear.app/bodnar-balazs/issue/DYD-3413)).
Every plant was rerun on the final head, those planted before Hop A included. Each row now names the
exact edit, the tests that failed and the first failing assertion. The plant tables are split by the
file they edit:
- [facade plants](./dyd-1741-test-tooling-facade-plants-facade.md): `gap_check.py`, the shipped
  manifest, the derived example and its sync script;
- [tool plants](./dyd-1741-test-tooling-facade-plants-tools.md): `run_tests.py`, `gate_adapter.py`,
  `gate_run.py`, verify-dydo's driver and the facade fixture.

## Method

A driver kept out of the repository (`/tmp/dyd3376-plants/driver.py`) applies one plant: an exact
edit whose anchor must occur exactly once. It then runs the plant's test classes through a pristine
copy of the facade, so a plant in `gap_check.py` never runs its own tests. It records every test
that failed and the first assertion message, restores the bytes, and kills any process left in a
case's scratch folder. Every run is capped (`systemd-run --user --scope -p MemoryMax=8G -p
MemorySwapMax=0`).

The edits are shown as the changed span in brackets, between a few characters of context before
and after it. A `·` is a space, so no edit reads as an identity (round 1 found A1 printed as one).
Every plant in `gap_check.py` also reddens `test_the_repository_example_is_the_canonical_runner`,
because the edit makes the canonical runner differ from its derived copy. The tables leave that test
out of their lists, and each row's message is the first failing test's own exception line, not the
first assertion anywhere in the run (round 2 found the byte comparison of that sync test printed
for C16 and V1–V9).

**Runs on the round 2 head.** All 145 Python plants ran on `3fa67cd6`, and all are red: each turned
at least one named test red. M17 was corrected after round 3 and rerun on `07f407de`, whose tested
files are unchanged from `3fa67cd6`. The driver now marks a plant whose run reports a `SyntaxError`
or `IndentationError` as COMPILE, never red, and no plant in the run does. Every one of the area's 84 Python test methods is reddened by at least
one plant. The 10 C# plants ran on `bf2c9166`, whose C# tree is unchanged at `3fa67cd6`, and all
are red; every one of the 6 C# methods is reddened by at least one.

## Python tests and the plants that redden them

| Test | File | Plants that redden it |
|---|---|---|
| `test_bare_and_help_invocations_create_no_result` | `test_facade_grammar.py` | P1 |
| `test_each_operation_runs_exactly_its_capability_in_manifest_order` | `test_facade_grammar.py` | P2, P3 |
| `test_test_forwards_the_arguments_after_the_separator_as_literal_argv` | `test_facade_grammar.py` | P4 |
| `test_requests_the_grammar_refuses_start_nothing_and_exit_2` | `test_facade_grammar.py` | P5 |
| `test_gate_coverage_is_the_deprecated_alias_of_report_coverage` | `test_facade_grammar.py` | P6, P7 |
| `test_mutation_replaces_its_one_base_item_with_the_since_value` | `test_facade_grammar.py` | P8 |
| `test_force_run_selects_test_static_and_coverage_of_every_stack_never_mutation` | `test_facade_grammar.py` | P9 |
| `test_capabilities_inspects_without_running_children_or_writing_results` | `test_facade_grammar.py` | P10 |
| `test_a_started_operation_writes_one_result_record_and_prints_its_path` | `test_facade_grammar.py` | P11, P12 |
| `test_the_candidate_names_the_committed_head_and_a_clean_tree` | `test_facade_grammar.py` | C10 |
| `test_a_manifest_or_destination_error_starts_nothing` | `test_facade_grammar.py` | P13, P14 |
| `test_row_state_follows_the_child_exit_and_capability` | `test_facade_rows.py` | R1, R2 |
| `test_an_unavailable_capability_is_a_failed_closed_row_with_its_reason` | `test_facade_rows.py` | C11 |
| `test_a_required_artifact_must_be_created_or_refreshed_by_the_child` | `test_facade_rows.py` | R3, H4 |
| `test_a_change_of_content_alone_or_of_metadata_alone_is_a_refresh` | `test_facade_rows.py` | H5, H6, H5b |
| `test_every_required_artifact_must_be_refreshed` | `test_facade_rows.py` | H7 |
| `test_a_directory_artifact_is_compared_recursively` | `test_facade_rows.py` | R3, R4, H5 |
| `test_the_aggregate_is_the_highest_priority_row_exit` | `test_facade_rows.py` | R1, R5 |
| `test_a_row_local_defect_skips_only_that_row` | `test_facade_rows.py` | P15, R5, R6 |
| `test_isolation_is_a_claim_the_manifest_must_evidence` | `test_facade_rows.py` | R6, R7 |
| `test_an_argv_executable_resolves_from_the_stack_working_directory` | `test_facade_rows.py` | R8 |
| `test_children_get_the_row_deadline_python_and_build_server_defaults` | `test_facade_rows.py` | R9, R10 |
| `test_each_row_gets_a_fresh_1800_second_deadline_plus_30_of_cleanup` | `test_facade_rows.py` | R11, R12, R13, H10, H11, H12 |
| `test_a_hung_row_is_stopped_and_no_later_row_is_dispatched` | `test_facade_rows.py` | R14, R15, R19, H3 |
| `test_an_interrupt_lets_the_adapter_clean_up_and_stops_every_later_row` | `test_facade_rows.py` | R16, R17, R18, H2 |
| `test_an_adapter_that_ignores_the_interrupt_is_ended_after_the_cleanup_window` | `test_facade_rows.py` | R15, H3 |
| `test_a_memory_max_above_the_default_or_malformed_stops_before_any_child` | `test_facade_memory_cap.py` | M1, M2 |
| `test_without_systemd_run_the_operation_runs_uncapped_and_says_so_once` | `test_facade_memory_cap.py` | M3 |
| `test_the_operation_reruns_once_in_a_capped_scope_of_the_callers_slice` | `test_facade_memory_cap.py` | M4, M5, M6, M7 |
| `test_a_caller_in_app_slice_or_outside_a_user_manager_keeps_the_default_placement` | `test_facade_memory_cap.py` | M8 |
| `test_a_cap_the_operation_cannot_establish_is_recorded_unavailable` | `test_facade_memory_cap.py` | M3, M9, M10 |
| `test_an_outer_scope_that_already_caps_the_run_is_inherited` | `test_facade_memory_cap.py` | M11, M12, M13 |
| `test_help_and_capabilities_take_no_cap` | `test_facade_memory_cap.py` | M14, M14b |
| `test_an_oom_kill_during_a_row_fails_it_as_a_cap_hit_whatever_the_child_returned` | `test_facade_memory_cap.py` | M15, M17 |
| `test_a_test_row_derived_from_a_cap_hit_coverage_row_fails_the_same_way` | `test_facade_memory_cap.py` | M15, M16 |
| `test_force_run_takes_the_test_verdict_from_the_one_coverage_run` | `test_facade_suite_verdict.py` | V1, V2 |
| `test_a_verdict_the_report_does_not_establish_is_invalid` | `test_facade_suite_verdict.py` | V1, V3, V4, V9 |
| `test_a_coverage_row_that_was_interrupted_or_never_ran_leaves_the_test_row_interrupted` | `test_facade_suite_verdict.py` | V1, V5 |
| `test_without_force_run_the_test_row_runs_its_own_suite` | `test_facade_suite_verdict.py` | C16 |
| `test_a_suite_verdict_needs_one_required_artifact_and_a_coverage_row` | `test_facade_suite_verdict.py` | V6, V7, V8 |
| `test_check_exits_2_until_the_example_carries_the_canonical_bytes` | `test_facade_suite_verdict.py` | S1, S2 |
| `test_the_repository_example_is_the_canonical_runner` | `test_facade_suite_verdict.py` | C12 |
| `test_a_scratch_folder_named_with_equals_or_newline_keeps_its_siblings` | `test_facade_fixture_safety.py` | C13 |
| `test_teardown_ends_a_hung_facade_and_every_process_it_started_within_its_bound` | `test_facade_fixture_safety.py` | H13 |
| `test_a_stand_in_refuses_a_write_outside_its_scratch_folder` | `test_facade_fixture_safety.py` | H1 |
| `test_the_suites_exit_code_is_the_runners` | `test_isolated_runner.py` | C14 |
| `test_the_run_sees_the_working_state_in_a_snapshot_of_its_own` | `test_isolated_runner.py` | I1, I2 |
| `test_the_snapshot_is_marked_before_anything_runs_in_it` | `test_isolated_runner.py` | I3 |
| `test_host_skill_discovery_folders_are_materialized_inside_the_snapshot` | `test_isolated_runner.py` | I4, I5 |
| `test_the_snapshot_is_removed_on_every_exit_path` | `test_isolated_runner.py` | I6, I7 |
| `test_an_interrupted_run_ends_the_suite_and_removes_the_snapshot` | `test_isolated_runner.py` | I6, I7, I8, H9 |
| `test_startup_prunes_only_marked_snapshots_older_than_the_configured_age` | `test_isolated_runner.py` | I6, I7, I9, I10, I11, I15 |
| `test_the_run_writes_no_shell_profile_and_carries_no_dydo_variable` | `test_isolated_runner.py` | I12, I13 |
| `test_the_suite_starts_no_build_server` | `test_isolated_runner.py` | C15 |
| `test_a_campaign_that_leaves_no_report_does_not_say_its_tests_failed` | `test_isolated_runner.py` | I6, I7, I16, H8 |
| `test_a_direct_run_takes_the_facades_cap_and_refuses_a_raised_one` | `test_isolated_runner.py` | C18 |
| `test_an_oom_kill_during_a_direct_run_fails_it_with_the_finding` | `test_isolated_runner.py` | I14 |
| `test_the_summary_is_published_beside_identical_run_evidence` | `test_adapter_summary.py` | A1, A2 |
| `test_the_exit_code_is_0_for_a_clean_pass_1_for_findings_and_2_for_gaps` | `test_adapter_summary.py` | A4 |
| `test_a_coverage_row_fails_only_on_its_failed_tests_and_notes_never_change_the_exit` | `test_adapter_summary.py` | A3, A5 |
| `test_a_collector_status_must_agree_with_its_findings_and_errors` | `test_adapter_summary.py` | A6, A6b, A6c |
| `test_a_surviving_publication_lock_is_an_error_never_a_silent_overwrite` | `test_adapter_summary.py` | A7 |
| `test_each_pin_names_its_lock_its_hash_and_every_resolved_version` | `test_adapter_summary.py` | A9 |
| `test_an_unreadable_or_malformed_lock_keeps_its_path_and_records_why` | `test_adapter_summary.py` | A8 |
| `test_both_interpreter_identities_are_recorded` | `test_adapter_summary.py` | A10 |
| `test_main_publishes_the_summary_beside_identical_run_evidence` | `test_adapter_main.py` | B6a |
| `test_commands_carry_ordered_native_evidence_and_only_the_supplied_environment` | `test_adapter_main.py` | B6a, B6c, B6d, B6e |
| `test_the_adapter_sets_appdata_and_defaults_nuget_packages_before_collecting` | `test_adapter_main.py` | B6a, B6f, B6g |
| `test_collector_rows_carry_their_status_artifacts_and_the_exit` | `test_adapter_main.py` | B6a, B6j |
| `test_tools_record_the_installed_dependency_bearing_interpreter` | `test_adapter_main.py` | B6a, B6h |
| `test_a_surviving_lock_exits_2_and_keeps_the_run_report` | `test_adapter_main.py` | B6a, B6b |
| `test_a_coverage_wrapper_row_inherits_its_streams` | `test_adapter_main.py` | B6a, B6f, B6i |
| `test_cleanup_deletes_only_scratch_records_it_and_repeats` | `test_verify_dydo_driver.py` | C1 |
| `test_cleanup_refuses_a_run_it_does_not_own_and_deletes_nothing` | `test_verify_dydo_driver.py` | C2, C3, C4, C5 |
| `test_a_busy_run_belongs_to_its_live_driver` | `test_verify_dydo_driver.py` | C6 |
| `test_unconfirmed_process_cleanup_retains_scratch_for_inspection` | `test_verify_dydo_driver.py` | C7 |
| `test_doctor_on_the_unchanged_candidate_runs_its_version_and_passes` | `test_verify_dydo_driver.py` | C17 |
| `test_doctor_refuses_each_changed_input_before_the_candidate_runs` | `test_verify_dydo_driver.py` | C1, C8, C9, D1, D2, D3, D4, D6 |
| `test_doctor_fails_when_the_candidate_version_fails` | `test_verify_dydo_driver.py` | C1, D5, C17 |
| `test_all_runs_each_stacks_declared_test_command` | `test_shipped_manifest.py` | B5a, B5c |
| `test_static_and_coverage_rows_run_the_adapter_and_require_its_summary` | `test_shipped_manifest.py` | B5a, B5e |
| `test_force_run_derives_each_test_verdict_from_the_declared_selectors` | `test_shipped_manifest.py` | B5a, B5b |
| `test_mutation_is_the_one_unavailable_capability` | `test_shipped_manifest.py` | B5a, B5d |
| `test_outside_git_the_manifest_resolves_from_the_runners_folder` | `test_shipped_manifest.py` | B5f |

## C# plants: `Commands/GapCheckCommand.cs` and the runner script

Each ran `GapCheckProcessTests` through `run_tests.py` under the gate lock and the cap. The table is
generated from that run: the failed methods, and the first one's own error message.

| Plant | Edit | Failed tests | First failing assertion |
|---|---|---|---|
| G1 | the runner's working directory is the caller's, not the configuration's | GapCheck_StartsTheRunnerInTheConfigDirectoryWithFixedThenCallerArguments | System.IO.FileNotFoundException : Could not find file '/tmp… |
| G2 | only the first caller argument is appended | GapCheck_StartsTheRunnerInTheConfigDirectoryWithFixedThenCallerArguments | Assert.Equal() Failure: Collections differ |
| G3 | the exit code collapses to 0 or 1 | GapCheck_ExitsWithTheRunnersExitCode | runner exit 2: dydo exit 1 |
| G4 | a start failure returns 1 | GapCheck_ConfigurationOrStartupFailure_ExitsTwoAndStartsNothing | a missing executable: exit 1 |
| G5 | `Kill(entireProcessTree: false)` | GapCheck_Cancelled_EndsTheRunnerAndExitsTwo | a process the runner started outlived the cancelled gap-che… |
| G5b | no kill on cancel | GapCheck_Cancelled_EndsTheRunnerAndExitsTwo | dydo gap-check did not exit after the interrupt |
| G6 | a relative runner resolves from the caller's folder | GapCheck_StartsTheRunnerInTheConfigDirectoryWithFixedThenCallerArguments | exit 2 |
| G7 | `LoadConfig` in place of `LoadConfigStrict` | GapCheck_ConfigurationOrStartupFailure_ExitsTwoAndStartsNothing | a null executable: exit 134 |
| G9 | a bare runner name resolves under the configuration folder, not the platform search | GapCheck_ResolvesABareOrAbsoluteRunner | sh: exit 2 |
| G8 | the runner script embeds the absolute `seen.txt` path in single quotes | GapCheck_AProjectNamedWithAnApostrophe_KeepsItsSiblingsUntouched, GapCheck_Cancelled_EndsTheRunnerAndExitsTwo, GapCheck_ExitsWithTheRunnersExitCode, GapCheck_ResolvesABareOrAbsoluteRunner, GapCheck_StartsTheRunnerInTheConfigDirectoryWithFixedThenCallerArguments | exit 2 |

## Plants that first stayed green or failed for the wrong reason, and what changed

- **G5.** The `sleep` inherited the CLI's stderr, and the row's message read it on success. So the
  row waited on the pipe until the `sleep` ended by itself. The `sleep` now has its streams detached,
  and the row reads liveness before any drain.
- **G7.** No row had a null element. The `[null]` rows reach a null dereference that strict
  validation refuses.
- **G9** (round 2). No plant reddened `GapCheck_ResolvesABareOrAbsoluteRunner`. G9 resolves a bare
  runner name under the configuration folder instead of by the platform search, and reddens it.
- **I8 and H9** (round 2). The runner's grandchild inherited the runner's pipes, so the interrupt
  row timed out on EOF before it read liveness. The grandchild now has its streams detached, and the
  row waits for the runner itself. Both plants now fail on the liveness assertion.
- **H2 and H3** (round 2). The adapter group's second member inherited its leader's pipes, so a
  surviving member made the facade's reader time out. The member's streams are now detached. H2 (a
  SIGINT to the leader alone) now fails on the member's missing cleanup marker, and H3 (a SIGKILL to
  the leader alone) on the member's liveness.
- **H5b** (round 2). The content-only row changed the size, so a digest dropped for a standalone
  file went unseen. The row now writes equal-length bytes under unchanged size, inode and times, and
  H5b reddens it.
- **H13** (round 2, DYD-3417). Teardown matched its processes by command line, which a stand-in
  leader started as `tools/child.py` does not carry. It now reads the `CHILD_SCRATCH` marker from
  each process's environment, and a row proves a bounded teardown with no survivor.
- **M17** (round 3). The plant deleted the only statement under `if self.cgroup:`, so the copied
  facade did not compile. All nine memory-cap rows "failed" on the `IndentationError`, and the index
  credited M17 to each. A compile failure is no red check (DYD-1734 step 6). M17 now keeps the hit and
  replaces only the scope-limit wording with `pass`. It reddens the cap-hit row alone, on the
  finding text: the row expects the Linux reason naming the configured scope limit and gets the bare
  `MemoryMax=4G` one.
- **V4, I8 and I14** (round 0) each became a row: a string exit beside a failure; a suite with a
  child of its own; a direct run's cap hit.
- **D3** (Hop B). Editing the hook also changed a generated file's hash, so the fixture check refused
  first. The hook row now records its hookless settings as generated.
- **C8 and C9** keep their round 0 edits. They now redden the Doctor row that replaced the one their
  first labels named.
- **M14** (round 0) looped: it reran the cap forever. It became M14 and M14b, one for the help path
  and one for the capabilities path.
