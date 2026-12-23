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
| I1 | `run_tests.py` | (nothing) [`········copy_dirty_files(worktree)\n` → (nothing)] (nothing) | test_the_run_sees_the_working_state_in_a_snapshot_of_its_own | AssertionError: Tuples differ: ('working … |
| I2 | `run_tests.py` | `\n············` [`dst.unlink(missing_ok=True)` → `pass`] (nothing) | test_the_run_sees_the_working_state_in_a_snapshot_of_its_own | AssertionError: Tuples differ: ('working … |
| I3 | `run_tests.py` | (nothing) [`········write_worktree_marker(worktree)…` → (nothing)] (nothing) | test_the_snapshot_is_marked_before_anything_runs_in_it | TypeError: 'NoneType' object is not subsc… |
| I4 | `run_tests.py` | (nothing) [`········materialize_skill_links(worktre…` → (nothing)] (nothing) | test_host_skill_discovery_folders_are_materialized_inside_the_snapshot | AssertionError: {'.claude/skills': [['alp… |
| I5 | `run_tests.py` | `··············` [`_mirror_host_skill_root(worktree,·relat…` → `pass`] (nothing) | test_host_skill_discovery_folders_are_materialized_inside_the_snapshot | AssertionError: {'.claude/skills': [['alp… |
| I6 | `run_tests.py` | `turncode\n····` [`finally` → `except·Exception:\n········raise\n····e…`] `:\n········_end_run(job,·worktre` | test_a_campaign_that_leaves_no_report_does_not_say_its_tests_failed, test_an_interrupted_run_ends_the_suite_and_removes_the_snapshot, test_startup_prunes_only_marked_snapshots_older_than_the_configured_age, test_the_snapshot_is_removed_on_every_exit_path | AssertionError: Lists differ: [] != ['dyd… |
| I7 | `run_tests.py` | `············` [`remove_worktree(worktree)` → `pass`] `\n\n\ndef·run_tests` | test_a_campaign_that_leaves_no_report_does_not_say_its_tests_failed, test_an_interrupted_run_ends_the_suite_and_removes_the_snapshot, test_startup_prunes_only_marked_snapshots_older_than_the_configured_age, test_the_snapshot_is_removed_on_every_exit_path | AssertionError: Lists differ: [] != ['dyd… |
| I8 | `run_tests.py` | `············` [`end_descendants(job)\n············` → (nothing)] `reap_adopted(job)` | test_an_interrupted_run_ends_the_suite_and_removes_the_snapshot | AssertionError: Lists differ: [False, Fal… |
| I9 | `run_tests.py` | `one:\n········` [`return·False` → `created·=·datetime(2000,·1,·1,·tzinfo=t…`] (nothing) | test_startup_prunes_only_marked_snapshots_older_than_the_configured_age | AssertionError: Lists differ: ['dydo-test… |
| I10 | `run_tests.py` | `_seconds()·>=·` [`max_age_seconds` → `0`] (nothing) | test_startup_prunes_only_marked_snapshots_older_than_the_configured_age | AssertionError: Lists differ: ['dydo-test… |
| I11 | `run_tests.py` | `age_seconds·=·` [`_stale_worktree_max_age_seconds()` → `STALE_TEST_WORKTREE_SECONDS`] (nothing) | test_startup_prunes_only_marked_snapshots_older_than_the_configured_age | AssertionError: Lists differ: ['dydo-test… |
| I12 | `run_tests.py` | (nothing) [`····env["SHELL"]·=·"dydo-test-no-shell"…` → (nothing)] (nothing) | test_the_run_writes_no_shell_profile_and_carries_no_dydo_variable | AssertionError: Lists differ: ["# the cal… |
| I13 | `run_tests.py` | `if·` [`not·key.startswith("DYDO_")` → `True`] `}` | test_the_run_writes_no_shell_profile_and_carries_no_dydo_variable | AssertionError: 'leak' is not None |
| I14 | `run_tests.py` | `····main(` [`cap` → `None`] `)\n` | test_an_oom_kill_during_a_direct_run_fails_it_with_the_finding | AssertionError: 1 != 0 : HEAD is now at c… |
| I15 | `run_tests.py` | `····if·not·` [`(path.name.startswith("dydo-test-")·and…` → `path.is_relative_to(temp_root`] `):` | test_startup_prunes_only_marked_snapshots_older_than_the_configured_age | AssertionError: False is not true |
| C1 | `control_dydo.py` | `mtree(scratch)` [(nothing) → `\n········shutil.rmtree(run·/·"evidence…`] (nothing) | test_cleanup_deletes_only_scratch_records_it_and_repeats, test_doctor_fails_when_the_candidate_version_fails, test_doctor_refuses_each_changed_input_before_the_candidate_runs | FileNotFoundError: [Errno 2] No such file… |
| C2 | `control_dydo.py` | `e(path):\n····` [`no_links(path)` → `return`] (nothing) | test_cleanup_refuses_a_run_it_does_not_own_and_deletes_nothing | AssertionError: 0 == 0 |
| C3 | `control_dydo.py` | `····require(` [`owner·==·{"schema":·1,·"run":·str(run),…` → `True`] `,` | test_cleanup_refuses_a_run_it_does_not_own_and_deletes_nothing | AssertionError: 0 == 0 |
| C4 | `control_dydo.py` | `····require(r` [`un.parent·==·RUNS.absolute()·and·r` → (nothing)] `e.fullmatch(r"[0-9a-f]{32}",·run` | test_cleanup_refuses_a_run_it_does_not_own_and_deletes_nothing | AssertionError: 0 == 0 |
| C5 | `control_dydo.py` | `UNS.absolute()` [`·and·re.fullmatch(r"[0-9a-f]{32}",·run.…` → (nothing)] `,` | test_cleanup_refuses_a_run_it_does_not_own_and_deletes_nothing | AssertionError: 0 == 0 |
| C6 | `control_dydo.py` | `th·lock.open("` [`x` → `w`] `",·encoding="utf-8")·as·handle:` | test_a_busy_run_belongs_to_its_live_driver | AssertionError: 0 == 0 |
| C7 | `control_dydo.py` | `········` [`require(result["cleanup_confirmed"],·"P…` → `pass`] (nothing) | test_unconfirmed_process_cleanup_retains_scratch_for_inspection | AssertionError: 0 == 0 |
| C8 | `control_dydo.py` | (nothing) [`····require(state["candidate"]·==·candi…` → (nothing)] (nothing) | test_doctor_refuses_each_changed_input_before_the_candidate_runs | AssertionError: 0 == 0 |
| C9 | `control_dydo.py` | `or).__name__})` [`\n············cleanup(run)` → (nothing)] (nothing) | test_doctor_refuses_each_changed_input_before_the_candidate_runs | AssertionError: True is not false |
| A1 | `gate_adapter.py` | `e_text(encoded` [(nothing) → `.replace("··",·"·")`] `,·encoding="utf-8")` | test_the_summary_is_published_beside_identical_run_evidence | AssertionError: b'{\n "candidate": {\n "c… |
| A2 | `gate_adapter.py` | `e·=·inventory.` [`relative_to(run.parent.parent).` → (nothing)] `as_posix()` | test_the_summary_is_published_beside_identical_run_evidence | AssertionError: {'path': 'assurance/run-a… |
| A3 | `gate_adapter.py` | `··exit_code·=·` [`1` → `exit_code`] `··#·Failed·tests` | test_a_coverage_row_fails_only_on_its_failed_tests_and_notes_never_change_the_exit | AssertionError: Tuples differ: (1, 1, Fal… |
| A4 | `gate_adapter.py` | `("notes",·[])}` [`·if·gate·==·"coverage"·else·{}` → (nothing)] (nothing) | test_the_exit_code_is_0_for_a_clean_pass_1_for_findings_and_2_for_gaps | AssertionError: 'notes' unexpectedly foun… |
| A5 | `gate_adapter.py` | `ete":·not·gaps` [`·and·not·notes.get("notes")` → (nothing)] `,` | test_a_coverage_row_fails_only_on_its_failed_tests_and_notes_never_change_the_exit | AssertionError: Tuples differ: (0, 0, Fal… |
| A6 | `gate_run.py` | `····if·` [`status·==·'fail'·and·(not·value['findin…` → `False`] `:` | test_a_collector_status_must_agree_with_its_findings_and_errors | AssertionError: ValueError not raised |
| A6b | `gate_run.py` | `····if·` [`status·==·'pass'·and·(value['findings']…` → `False`] `:` | test_a_collector_status_must_agree_with_its_findings_and_errors | AssertionError: ValueError not raised |
| A6c | `gate_run.py` | `····if·` [`status·==·'error'·and·not·value['errors…` → `False`] `:` | test_a_collector_status_must_agree_with_its_findings_and_errors | AssertionError: ValueError not raised |
| A7 | `gate_adapter.py` | `Y·\|·os.O_CREAT` [`·\|·os.O_EXCL` → (nothing)] (nothing) | test_a_surviving_publication_lock_is_an_error_never_a_silent_overwrite | AssertionError: ValueError not raised |
| A8 | `gate_adapter.py` | `}\n····except·` [`REPORT_DEFECTS` → `OSError`] `·as·error:` | test_an_unreadable_or_malformed_lock_keeps_its_path_and_records_why | json.decoder.JSONDecodeError: Expecting p… |
| A9 | `gate_adapter.py` | `·_sha256(path)` [(nothing) → `[:8]`] `,` | test_each_pin_names_its_lock_its_hash_and_every_resolved_version | AssertionError: {'pyt[74 chars]cebd6dc537… |
| A10 | `gate_adapter.py` | `python_version` [`()` → `_tuple()[0]`] `}` | test_both_interpreter_identities_are_recorded | AssertionError: '3.14.4' != '3' |
| I16 | `run_tests.py` | `····if·` [`rc·==·2·and·args.assurance_output` → `False`] `:` | test_a_campaign_that_leaves_no_report_does_not_say_its_tests_failed | AssertionError: Regex matched: 'Tests fai… |
| H1 | `facade_fixture.py` | `····if·` [`not·path.resolve().is_relative_to(scrat…` → `False`] `:\n········sys.exit(f"stand-in·{` | test_a_stand_in_refuses_a_write_outside_its_scratch_folder | AssertionError: 'sentinel' != 'overwritte… |
| H8 | `run_tests.py` | `········p` [`rint(f"\n··Coverage·measurement·or·coll…` → `ass`] (nothing) | test_a_campaign_that_leaves_no_report_does_not_say_its_tests_failed | AssertionError: Regex didn't match: '(?i)… |
| H9 | `run_tests.py` | `············` [`end_descendants(job)\n············` → (nothing)] `reap_adopted(job)` | test_an_interrupted_run_ends_the_suite_and_removes_the_snapshot | AssertionError: Lists differ: [False, Fal… |
| B6a | `gate_adapter.py` | `rs"·/·f"{args.` [`stack}-{args.gate` → `gate}-{args.stack`] `}.json"` | test_a_coverage_wrapper_row_inherits_its_streams, test_a_surviving_lock_exits_2_and_keeps_the_run_report, test_collector_rows_carry_their_status_artifacts_and_the_exit, test_commands_carry_ordered_native_evidence_and_only_the_supplied_environment, test_main_publishes_the_summary_beside_identical_run_evidence, test_the_adapter_sets_appdata_and_defaults_nuget_packages_before_collecting, test_tools_record_the_installed_dependency_bearing_interpreter | FileNotFoundError: [Errno 2] No such file… |
| B6b | `gate_adapter.py` | `·······return·` [`2` → `0`] (nothing) | test_a_surviving_lock_exits_2_and_keeps_the_run_report | AssertionError: 2 != 0 : |
| B6c | `gate_adapter.py` | `environment":·` [`row.get("environment",·{})` → `{**os.environ,·**row.get("environment",…`] `,·"exit":·row["exit_code"],` | test_commands_carry_ordered_native_evidence_and_only_the_supplied_environment | AssertionError: {'SUPPLIED_BY_GATE': 'yes… |
| B6d | `gate_adapter.py` | `tdoutSha256":·` [`row.get("stdout_sha256")` → `None`] `,` | test_commands_carry_ordered_native_evidence_and_only_the_supplied_environment | AssertionError: '8b35075ac2be78beba9493f7… |
| B6e | `gate_adapter.py` | `····"stdout":·` [`project_stream(row["stdout"],·run)` → `row["stdout"]`] `,` | test_commands_carry_ordered_native_evidence_and_only_the_supplied_environment | AssertionError: True is not false : /tmp/… |
| B6f | `gate_adapter.py` | (nothing) [`····os.environ["APPDATA"]·=·str(local)\n` → (nothing)] (nothing) | test_a_coverage_wrapper_row_inherits_its_streams, test_the_adapter_sets_appdata_and_defaults_nuget_packages_before_collecting | AssertionError: {'APPDATA': '/tmp/dydo-fa… |
| B6g | `gate_adapter.py` | `····os.environ` [`.setdefault("NUGET_PACKAGES",·str(Path.…` → `["NUGET_PACKAGES"]·=·str(Path.home()·/·…`] `)` | test_the_adapter_sets_appdata_and_defaults_nuget_packages_before_collecting | AssertionError: Lists differ: ['/tm[54 ch… |
| B6h | `gate_adapter.py` | `(Path(root)·/·` [`STATIC_GATE_INTERPRETER` → `"missing"`] `,` | test_tools_record_the_installed_dependency_bearing_interpreter | AssertionError: {'pat[35 chars]n', 'sha25… |
| B6i | `gate_adapter.py` | `environment":·` [`_supplied_environment()` → `{}`] `,·"exit":·exit_code,` | test_a_coverage_wrapper_row_inherits_its_streams | AssertionError: {'APPDATA': '/tmp/dydo-fa… |
| B6j | `gate_adapter.py` | `artifacts"]·=·` [`artifacts.get(name,·[])` → `[]`] (nothing) | test_collector_rows_carry_their_status_artifacts_and_the_exit | ValueError: not enough values to unpack (… |
| D1 | `control_dydo.py` | (nothing) [`····require(state["build"]·==·build_has…` → (nothing)] (nothing) | test_doctor_refuses_each_changed_input_before_the_candidate_runs | AssertionError: 0 == 0 |
| D2 | `control_dydo.py` | (nothing) [`····require((run·/·"scratch/project/.gi…` → (nothing)] (nothing) | test_doctor_refuses_each_changed_input_before_the_candidate_runs | AssertionError: 0 == 0 |
| D3 | `control_dydo.py` | `····` [`installed_hook(run)\n····` → (nothing)] `require(state["fixture"]` | test_doctor_refuses_each_changed_input_before_the_candidate_runs | AssertionError: 0 == 0 |
| D4 | `control_dydo.py` | (nothing) [`····require(state["fixture"]·==·fixture…` → (nothing)] (nothing) | test_doctor_refuses_each_changed_input_before_the_candidate_runs | AssertionError: 0 == 0 |
| D5 | `control_dydo.py` | `····` [`success(cli(run,·"doctor",·["--version"…` → `cli(run,·"doctor",·["--version"]`] `)` | test_doctor_fails_when_the_candidate_version_fails | AssertionError: 0 == 0 |
| D6 | `control_dydo.py` | (nothing) [`····require(state["candidate"]·==·candi…` → (nothing)] (nothing) | test_doctor_refuses_each_changed_input_before_the_candidate_runs | AssertionError: 0 == 0 |
| C13 | `facade_fixture.py` | `action["path"]` [(nothing) → `.split("=")[0]`] `)` | test_a_scratch_folder_named_with_equals_or_newline_keeps_its_siblings | AssertionError: 0 != 2 : exit 2 |
| C14 | `run_tests.py` | `·······return·` [`result.returncode` → `min(result.returncode,·1)`] `\n` | test_the_suites_exit_code_is_the_runners | AssertionError: 7 != 1 : HEAD is now at 0… |
| C15 | `run_tests.py` | `ompilation":·"` [`fals` → `tru`] `e",` | test_the_suite_starts_no_build_server | AssertionError: {'MSB[35 chars]_CLI_USE_M… |
| C17 | `control_dydo.py` | `e"]·==·"ready"` [(nothing) → `·and·False`] `,·"Run·is·not·ready")` | test_doctor_fails_when_the_candidate_version_fails, test_doctor_on_the_unchanged_candidate_runs_its_version_and_passes | ValueError: Run is not ready |
| C18 | `run_tests.py` | `········cap·=·` [`memory_cap()` → `None`] (nothing) | test_a_direct_run_takes_the_facades_cap_and_refuses_a_raised_one | AssertionError: 2 != 0 : HEAD is now at c… |
| H13 | `facade_fixture.py` | `·······return·` [`marker·in·b"\0"·+·Path(f"/proc/{pid}/en…` → `str(self.scratch).encode()·in·Path(f"/p…`] `").read_bytes()` | test_teardown_ends_a_hung_facade_and_every_process_it_started_within_its_bound | AssertionError: Lists differ: [] != [9930… |
