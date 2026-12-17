---
area: project
type: reference
---

# DYD-3376 - Plants on the runner, the adapter, the driver and the fixture

Part of the [plant record](./dyd-1741-test-tooling-facade-plants.md), which gives the method and
the per-test index. Plants on `run_tests.py`, `gate_adapter.py`, `gate_run.py`, verify-dydo's
`control_dydo.py` and the facade fixture. Edit: the context before the change, then the removed and
the added text (`·` is a space).

| Plant | File | Edit (from → to) | Failed tests | First failing assertion |
|---|---|---|---|---|
| I1 | `run_tests.py` | (nothing): `········copy_dirty_files(worktree)\n` → (nothing) | test_the_run_sees_the_working_state_in_a_snapshot_of_its_own | AssertionError: Tuples differ: ('working state\… |
| I2 | `run_tests.py` | `\n············`: `dst.unlink(missing_ok=True)` → `pass` | test_the_run_sees_the_working_state_in_a_snapshot_of_its_own | AssertionError: Tuples differ: ('working state\… |
| I3 | `run_tests.py` | (nothing): `········write_worktree_marker(worktree)…` → (nothing) | test_the_snapshot_is_marked_before_anything_runs_in_it | TypeError: 'NoneType' object is not subscriptab… |
| I4 | `run_tests.py` | (nothing): `········materialize_skill_links(worktre…` → (nothing) | test_host_skill_discovery_folders_are_materialized_inside_the_snapshot | AssertionError: {'.claude/skills': [['alpha', T… |
| I5 | `run_tests.py` | `··············`: `_mirror_host_skill_root(worktree,·relat…` → `pass` | test_host_skill_discovery_folders_are_materialized_inside_the_snapshot | AssertionError: {'.claude/skills': [['alpha', T… |
| I6 | `run_tests.py` | `turncode\n····`: `finally` → `except·Exception:\n········raise\n····e…` | test_a_campaign_that_leaves_no_report_does_not_say_its_tests_failed, test_an_interrupted_run_ends_the_suite_and_removes_the_snapshot, test_startup_prunes_only_marked_snapshots_older_than_the_configured_age, test_the_snapshot_is_removed_on_every_exit_path | AssertionError: Lists differ: [] != ['dydo-test… |
| I7 | `run_tests.py` | `············`: `remove_worktree(worktree)` → `pass` | test_a_campaign_that_leaves_no_report_does_not_say_its_tests_failed, test_an_interrupted_run_ends_the_suite_and_removes_the_snapshot, test_startup_prunes_only_marked_snapshots_older_than_the_configured_age, test_the_snapshot_is_removed_on_every_exit_path | AssertionError: Lists differ: [] != ['dydo-test… |
| I8 | `run_tests.py` | `············`: `end_descendants(job)\n············` → (nothing) | test_an_interrupted_run_ends_the_suite_and_removes_the_snapshot | (the row's own failure message) |
| I9 | `run_tests.py` | `one:\n········`: `return·False` → `created·=·datetime(2000,·1,·1,·tzinfo=t…` | test_startup_prunes_only_marked_snapshots_older_than_the_configured_age | AssertionError: Lists differ: ['dydo-test-unmar… |
| I10 | `run_tests.py` | `_seconds()·>=·`: `max_age_seconds` → `0` | test_startup_prunes_only_marked_snapshots_older_than_the_configured_age | AssertionError: Lists differ: ['dydo-test-unmar… |
| I11 | `run_tests.py` | `age_seconds·=·`: `_stale_worktree_max_age_seconds()` → `STALE_TEST_WORKTREE_SECONDS` | test_startup_prunes_only_marked_snapshots_older_than_the_configured_age | AssertionError: Lists differ: ['dydo-test-unmar… |
| I12 | `run_tests.py` | (nothing): `····env["SHELL"]·=·"dydo-test-no-shell"…` → (nothing) | test_the_run_writes_no_shell_profile_and_carries_no_dydo_variable | AssertionError: Lists differ: ["# the caller's … |
| I13 | `run_tests.py` | `if·`: `not·key.startswith("DYDO_")` → `True` | test_the_run_writes_no_shell_profile_and_carries_no_dydo_variable | AssertionError: 'leak' is not None |
| I14 | `run_tests.py` | `····main(`: `cap` → `None` | test_an_oom_kill_during_a_direct_run_fails_it_with_the_finding | AssertionError: 1 != 0 : HEAD is now at 0c645c3… |
| I15 | `run_tests.py` | `····if·not·`: `(path.name.startswith("dydo-test-")·and…` → `path.is_relative_to(temp_root` | test_startup_prunes_only_marked_snapshots_older_than_the_configured_age | AssertionError: False is not true |
| C1 | `control_dydo.py` | `mtree(scratch)`: (nothing) → `\n········shutil.rmtree(run·/·"evidence…` | test_cleanup_deletes_only_scratch_records_it_and_repeats, test_doctor_fails_when_the_candidate_version_fails, test_doctor_refuses_each_changed_input_before_the_candidate_runs | FileNotFoundError: [Errno 2] No such file or di… |
| C2 | `control_dydo.py` | `e(path):\n····`: `no_links(path)` → `return` | test_cleanup_refuses_a_run_it_does_not_own_and_deletes_nothing | AssertionError: 0 == 0 |
| C3 | `control_dydo.py` | `····require(`: `owner·==·{"schema":·1,·"run":·str(run),…` → `True` | test_cleanup_refuses_a_run_it_does_not_own_and_deletes_nothing | AssertionError: 0 == 0 |
| C4 | `control_dydo.py` | `····require(r`: `un.parent·==·RUNS.absolute()·and·r` → (nothing) | test_cleanup_refuses_a_run_it_does_not_own_and_deletes_nothing | AssertionError: 0 == 0 |
| C5 | `control_dydo.py` | `UNS.absolute()`: `·and·re.fullmatch(r"[0-9a-f]{32}",·run.…` → (nothing) | test_cleanup_refuses_a_run_it_does_not_own_and_deletes_nothing | AssertionError: 0 == 0 |
| C6 | `control_dydo.py` | `th·lock.open("`: `x` → `w` | test_a_busy_run_belongs_to_its_live_driver | AssertionError: 0 == 0 |
| C7 | `control_dydo.py` | `········`: `require(result["cleanup_confirmed"],·"P…` → `pass` | test_unconfirmed_process_cleanup_retains_scratch_for_inspection | AssertionError: 0 == 0 |
| C8 | `control_dydo.py` | (nothing): `····require(state["candidate"]·==·candi…` → (nothing) | test_doctor_refuses_each_changed_input_before_the_candidate_runs | AssertionError: 0 == 0 |
| C9 | `control_dydo.py` | `or).__name__})`: `\n············cleanup(run)` → (nothing) | test_doctor_refuses_each_changed_input_before_the_candidate_runs | AssertionError: True is not false |
| A1 | `gate_adapter.py` | `e_text(encoded`: (nothing) → `.replace("··",·"·")` | test_the_summary_is_published_beside_identical_run_evidence | AssertionError: b'{\n "candidate": {\n "commit"… |
| A2 | `gate_adapter.py` | `e·=·inventory.`: `relative_to(run.parent.parent).` → (nothing) | test_the_summary_is_published_beside_identical_run_evidence | AssertionError: {'path': 'assurance/run-aaaaaaa… |
| A3 | `gate_adapter.py` | `··exit_code·=·`: `1` → `exit_code` | test_a_coverage_row_fails_only_on_its_failed_tests_and_notes_never_change_the_exit | AssertionError: Tuples differ: (1, 1, False) !=… |
| A4 | `gate_adapter.py` | `("notes",·[])}`: `·if·gate·==·"coverage"·else·{}` → (nothing) | test_the_exit_code_is_0_for_a_clean_pass_1_for_findings_and_2_for_gaps | AssertionError: 'notes' unexpectedly found in {… |
| A5 | `gate_adapter.py` | `ete":·not·gaps`: `·and·not·notes.get("notes")` → (nothing) | test_a_coverage_row_fails_only_on_its_failed_tests_and_notes_never_change_the_exit | AssertionError: Tuples differ: (0, 0, False) !=… |
| A6 | `gate_run.py` | `····if·`: `status·==·'fail'·and·(not·value['findin…` → `False` | test_a_collector_status_must_agree_with_its_findings_and_errors | AssertionError: ValueError not raised |
| A6b | `gate_run.py` | `····if·`: `status·==·'pass'·and·(value['findings']…` → `False` | test_a_collector_status_must_agree_with_its_findings_and_errors | AssertionError: ValueError not raised |
| A6c | `gate_run.py` | `····if·`: `status·==·'error'·and·not·value['errors…` → `False` | test_a_collector_status_must_agree_with_its_findings_and_errors | AssertionError: ValueError not raised |
| A7 | `gate_adapter.py` | `Y·\|·os.O_CREAT`: `·\|·os.O_EXCL` → (nothing) | test_a_surviving_publication_lock_is_an_error_never_a_silent_overwrite | AssertionError: ValueError not raised |
| A8 | `gate_adapter.py` | `}\n····except·`: `REPORT_DEFECTS` → `OSError` | test_an_unreadable_or_malformed_lock_keeps_its_path_and_records_why | (the row's own failure message) |
| A9 | `gate_adapter.py` | `·_sha256(path)`: (nothing) → `[:8]` | test_each_pin_names_its_lock_its_hash_and_every_resolved_version | AssertionError: {'pyt[74 chars]cebd6dc5374f0398… |
| A10 | `gate_adapter.py` | `python_version`: `()` → `_tuple()[0]` | test_both_interpreter_identities_are_recorded | AssertionError: '3.14.4' != '3' |
| I16 | `run_tests.py` | `····if·`: `rc·==·2·and·args.assurance_output` → `False` | test_a_campaign_that_leaves_no_report_does_not_say_its_tests_failed | AssertionError: Regex matched: 'Tests failed' m… |
| H1 | `facade_fixture.py` | `····if·`: `not·path.resolve().is_relative_to(scrat…` → `False` | test_a_stand_in_refuses_a_write_outside_its_scratch_folder | AssertionError: 'sentinel' != 'overwritten' |
| H8 | `run_tests.py` | `········p`: `rint(f"\n··Coverage·measurement·or·coll…` → `ass` | test_a_campaign_that_leaves_no_report_does_not_say_its_tests_failed | AssertionError: Regex didn't match: '(?i)\\b(me… |
| H9 | `run_tests.py` | `············`: `end_descendants(job)\n············` → (nothing) | test_an_interrupted_run_ends_the_suite_and_removes_the_snapshot | (the row's own failure message) |
| B6a | `gate_adapter.py` | `rs"·/·f"{args.`: `stack}-{args.gate` → `gate}-{args.stack` | test_a_coverage_wrapper_row_inherits_its_streams, test_a_surviving_lock_exits_2_and_keeps_the_run_report, test_collector_rows_carry_their_status_artifacts_and_the_exit, test_commands_carry_ordered_native_evidence_and_only_the_supplied_environment, test_main_publishes_the_summary_beside_identical_run_evidence, test_the_adapter_sets_appdata_and_defaults_nuget_packages_before_collecting, test_tools_record_the_installed_dependency_bearing_interpreter | FileNotFoundError: [Errno 2] No such file or di… |
| B6b | `gate_adapter.py` | `·······return·`: `2` → `0` | test_a_surviving_lock_exits_2_and_keeps_the_run_report | AssertionError: 2 != 0 : |
| B6c | `gate_adapter.py` | `environment":·`: `row.get("environment",·{})` → `{**os.environ,·**row.get("environment",…` | test_commands_carry_ordered_native_evidence_and_only_the_supplied_environment | AssertionError: {'SUPPLIED_BY_GATE': 'yes'} != … |
| B6d | `gate_adapter.py` | `tdoutSha256":·`: `row.get("stdout_sha256")` → `None` | test_commands_carry_ordered_native_evidence_and_only_the_supplied_environment | AssertionError: '91c3175fd8f145bae319ab6625fc3a… |
| B6e | `gate_adapter.py` | `····"stdout":·`: `project_stream(row["stdout"],·run)` → `row["stdout"]` | test_commands_carry_ordered_native_evidence_and_only_the_supplied_environment | AssertionError: True is not false : /tmp/dydo-f… |
| B6f | `gate_adapter.py` | (nothing): `····os.environ["APPDATA"]·=·str(local)\n` → (nothing) | test_a_coverage_wrapper_row_inherits_its_streams, test_the_adapter_sets_appdata_and_defaults_nuget_packages_before_collecting | AssertionError: {'APPDATA': '/tmp/dydo-facade-t… |
| B6g | `gate_adapter.py` | `····os.environ`: `.setdefault("NUGET_PACKAGES",·str(Path.…` → `["NUGET_PACKAGES"]·=·str(Path.home()·/·…` | test_the_adapter_sets_appdata_and_defaults_nuget_packages_before_collecting | AssertionError: Lists differ: ['/tm[54 chars]pp… |
| B6h | `gate_adapter.py` | `(Path(root)·/·`: `STATIC_GATE_INTERPRETER` → `"missing"` | test_tools_record_the_installed_dependency_bearing_interpreter | AssertionError: {'pat[35 chars]n', 'sha256': '4… |
| B6i | `gate_adapter.py` | `environment":·`: `_supplied_environment()` → `{}` | test_a_coverage_wrapper_row_inherits_its_streams | AssertionError: {'APPDATA': '/tmp/dydo-facade-t… |
| B6j | `gate_adapter.py` | `artifacts"]·=·`: `artifacts.get(name,·[])` → `[]` | test_collector_rows_carry_their_status_artifacts_and_the_exit | ValueError: not enough values to unpack (expect… |
| D1 | `control_dydo.py` | (nothing): `····require(state["build"]·==·build_has…` → (nothing) | test_doctor_refuses_each_changed_input_before_the_candidate_runs | AssertionError: 0 == 0 |
| D2 | `control_dydo.py` | (nothing): `····require((run·/·"scratch/project/.gi…` → (nothing) | test_doctor_refuses_each_changed_input_before_the_candidate_runs | AssertionError: 0 == 0 |
| D3 | `control_dydo.py` | `····`: `installed_hook(run)\n····` → (nothing) | test_doctor_refuses_each_changed_input_before_the_candidate_runs | AssertionError: 0 == 0 |
| D4 | `control_dydo.py` | (nothing): `····require(state["fixture"]·==·fixture…` → (nothing) | test_doctor_refuses_each_changed_input_before_the_candidate_runs | AssertionError: 0 == 0 |
| D5 | `control_dydo.py` | `····`: `success(cli(run,·"doctor",·["--version"…` → `cli(run,·"doctor",·["--version"]` | test_doctor_fails_when_the_candidate_version_fails | AssertionError: 0 == 0 |
| D6 | `control_dydo.py` | (nothing): `····require(state["candidate"]·==·candi…` → (nothing) | test_doctor_refuses_each_changed_input_before_the_candidate_runs | AssertionError: 0 == 0 |
| C13 | `facade_fixture.py` | `action["path"]`: (nothing) → `.split("=")[0]` | test_a_scratch_folder_named_with_equals_or_newline_keeps_its_siblings | AssertionError: 0 != 2 : exit 2 |
| C14 | `run_tests.py` | `·······return·`: `result.returncode` → `min(result.returncode,·1)` | test_the_suites_exit_code_is_the_runners | AssertionError: 7 != 1 : HEAD is now at 4ec5ec4… |
| C15 | `run_tests.py` | `ompilation":·"`: `fals` → `tru` | test_the_suite_starts_no_build_server | AssertionError: {'MSB[35 chars]_CLI_USE_MSBUILD… |
| C17 | `control_dydo.py` | `e"]·==·"ready"`: (nothing) → `·and·False` | test_doctor_fails_when_the_candidate_version_fails, test_doctor_on_the_unchanged_candidate_runs_its_version_and_passes | AssertionError: 0 != 1 : Traceback (most recent… |
| C18 | `run_tests.py` | `········cap·=·`: `memory_cap()` → `None` | test_a_direct_run_takes_the_facades_cap_and_refuses_a_raised_one | AssertionError: 2 != 0 : HEAD is now at 3ac1a9d… |
