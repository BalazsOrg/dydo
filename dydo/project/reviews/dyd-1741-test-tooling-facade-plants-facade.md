---
area: project
type: reference
---

# DYD-3376 - Plants on the facade

Part of the [plant record](./dyd-1741-test-tooling-facade-plants.md), which gives the method and
the per-test index. Plants on `gap_check.py`, the shipped `gap_check.json`, the derived
`gap-check.example.py` and `sync_testing_example.py`. Edit: the context before the change, then
the removed and the added text (`·` is a space).

| Plant | File | Edit (from → to) | Failed tests | First failing assertion |
|---|---|---|---|---|
| P1 | `gap_check.py` | `HELP);·return·` [`2` → `0`] (nothing) | test_bare_and_help_invocations_create_no_result | AssertionError: 2 != 0 : exit 0 |
| P2 | `gap_check.py` | `n·operation,·"` [(nothing) → `static"·if·operation·==·"all"·else·"`] `test"` | test_each_operation_runs_exactly_its_capability_in_manifest_order | AssertionError: Lists differ: ['alpha-tes… |
| P3 | `gap_check.py` | `return·` [`[item·for·item·in·all_stacks·if·names·i…` → `sorted([item·for·item·in·all_stacks·if·…`] (nothing) | test_each_operation_runs_exactly_its_capability_in_manifest_order | AssertionError: Lists differ: ['alpha-tes… |
| P4 | `gap_check.py` | `······argv·+=·` [`forwarded` → `["·".join(forwarded)]·if·forwarded·else…`] (nothing) | test_test_forwards_the_arguments_after_the_separator_as_literal_argv | AssertionError: Lists differ: ['--filter'… |
| P5 | `gap_check.py` | `····` [`if·operation·!=·"test":\n········raise·…` → `pass`] (nothing) | test_requests_the_grammar_refuses_start_nothing_and_exit_2 | AssertionError: 2 != 0 : exit 0 |
| P6 | `gap_check.py` | (nothing) [`········print(DEPRECATED_COVERAGE_ALIAS…` → (nothing)] (nothing) | test_gate_coverage_is_the_deprecated_alias_of_report_coverage | AssertionError: 'gate coverage is a depre… |
| P7 | `gap_check.py` | `······return·"` [`report` → `gate`] `",·capability` | test_gate_coverage_is_the_deprecated_alias_of_report_coverage | AssertionError: 'report coverage' != 'gat… |
| P8 | `gap_check.py` | (nothing) [`·or·any("{base}"·in·item·and·item·!=·"{…` → (nothing)] (nothing) | test_mutation_replaces_its_one_base_item_with_the_since_value | AssertionError: 2 != 0 : exit 0 |
| P9 | `gap_check.py` | `rce-run",·CAPS` [`[:3]` → (nothing)] `,·None,·None,·[]` | test_force_run_selects_test_static_and_coverage_of_every_stack_never_mutation | AssertionError: 0 != 2 : exit 2 |
| P10 | `gap_check.py` | `··exit_code·=·` [`2` → `0`] (nothing) | test_capabilities_inspects_without_running_children_or_writing_results | AssertionError: 2 != 0 : exit 0 |
| P11 | `gap_check.py` | `nt(time.time()` [`·*·1000` → (nothing)] `)}-` | test_a_started_operation_writes_one_result_record_and_prints_its_path | AssertionError: Regex didn't match: '^run… |
| P12 | `gap_check.py` | `"dirty":·` [`bool(dirty.stdout)` → `False`] (nothing) | test_a_started_operation_writes_one_result_record_and_prints_its_path | AssertionError: {'commit': 'unknown', 'di… |
| P13 | `gap_check.py` | `destination·=·` [`contained(root,·value` → `(root·/·value).resolve(`] `)\n····if·not·destination:` | test_a_manifest_or_destination_error_starts_nothing | AssertionError: Lists differ: [] != ['alp… |
| P14 | `gap_check.py` | (nothing) [`····if·len(set(names))·!=·len(names):\n…` → (nothing)] (nothing) | test_a_manifest_or_destination_error_starts_nothing | AssertionError: 2 != 0 : exit 0 |
| P15 | `gap_check.py` | `····if·` [`capability·!=·"test"·and·not·any(item["…` → `False`] `:` | test_a_row_local_defect_skips_only_that_row | AssertionError: 2 != 0 : exit 0 |
| R1 | `gap_check.py` | `eturncode·in·(` [`2,·130` → `130,`] `):` | test_row_state_follows_the_child_exit_and_capability, test_the_aggregate_is_the_highest_priority_row_exit | AssertionError: Tuples differ: ('invalid'… |
| R2 | `gap_check.py` | `if·c` [`apability·!=·"test"·and·c` → (nothing)] `hild.returncode·in·(2,·130):` | test_row_state_follows_the_child_exit_and_capability | AssertionError: Tuples differ: ('failed',… |
| R3 | `gap_check.py` | `urrent·is·None` [`·or·current·==·previous` → (nothing)] `:` | test_a_directory_artifact_is_compared_recursively, test_a_required_artifact_must_be_created_or_refreshed_by_the_child | AssertionError: 'invalid' != 'passed' |
| R4 | `gap_check.py` | `ntries·=·[path` [`,·*sorted(path.rglob("*"))]·if·path.is_…` → (nothing)] `]` | test_a_directory_artifact_is_compared_recursively | AssertionError: 'passed' != 'invalid' |
| R5 | `gap_check.py` | `rrupted·else·m` [`ax` → `in`] `((EXITS[row["state"]]` | test_a_row_local_defect_skips_only_that_row, test_the_aggregate_is_the_highest_priority_row_exit | AssertionError: 2 != 0 : exit 0 |
| R6 | `gap_check.py` | `····if·state·` [(nothing) → `==·"invalid":\n········raise·ContractEr…`] `!=·"configured":\n········return` | test_a_row_local_defect_skips_only_that_row, test_isolation_is_a_claim_the_manifest_must_evidence | AssertionError: 2 != 130 : exit 130 |
| R7 | `gap_check.py` | `and·path·` [`and·path.is_file()·` → (nothing)] `else·("invalid"` | test_isolation_is_a_claim_the_manifest_must_evidence | AssertionError: 'invalid' != 'passed' |
| R8 | `gap_check.py` | `·executable·=·` [`(working_directory·/·executable)` → `executable`] `.resolve()` | test_an_argv_executable_resolves_from_the_stack_working_directory | AssertionError: 0 != 2 : exit 2 |
| R9 | `gap_check.py` | (nothing) [`"PYTHON":·sys.executable,·` → (nothing)] (nothing) | test_children_get_the_row_deadline_python_and_build_server_defaults | AssertionError: '/usr/bin/python3.14' != … |
| R10 | `gap_check.py` | `····os.environ` [`.setdefault(names.get(name.upper(),·nam…` → `[names.get(name.upper(),·name)]·=·value`] (nothing) | test_children_get_the_row_deadline_python_and_build_server_defaults | AssertionError: {'MSB[19 chars]E': '', 'U… |
| R11 | `gap_check.py` | `DS_MAXIMUM·=·1` [`8` → `7`] `00` | test_each_row_gets_a_fresh_1800_second_deadline_plus_30_of_cleanup | AssertionError: 691362.518589112 not grea… |
| R12 | `gap_check.py` | `ic()·+·seconds` [`·+·CLEANUP_SECONDS` → (nothing)] (nothing) | test_each_row_gets_a_fresh_1800_second_deadline_plus_30_of_cleanup | AssertionError: 691445.109904914 not grea… |
| R13 | `gap_check.py` | `···deadline·=·` [`time.monotonic()·+·seconds·+·CLEANUP_SE…` → `FIRST.setdefault(0,·time.monotonic()·+·…`] (nothing) | test_each_row_gets_a_fresh_1800_second_deadline_plus_30_of_cleanup | AssertionError: 691488.374914976 not grea… |
| R14 | `gap_check.py` | `ent,·before),·` [`current["state"]·==·"interrupted"` → `False`] (nothing) | test_a_hung_row_is_stopped_and_no_later_row_is_dispatched | AssertionError: Lists differ: ['alpha-sta… |
| R15 | `gap_check.py` | `············` [`os.killpg(child.pid,·signal.SIGKILL)` → `pass`] `\n········except·ProcessLookupEr` | test_a_hung_row_is_stopped_and_no_later_row_is_dispatched, test_an_adapter_that_ignores_the_interrupt_is_ended_after_the_cleanup_window | subprocess.TimeoutExpired: Command '['/us… |
| R16 | `gap_check.py` | `id,·signal.SIG` [`INT` → `KILL`] `)` | test_an_interrupt_lets_the_adapter_clean_up_and_stops_every_later_row | FileNotFoundError: [Errno 2] No such file… |
| R17 | `gap_check.py` | `········if·` [`interrupted·or·` → (nothing)] `halted:\n············break` | test_an_interrupt_lets_the_adapter_clean_up_and_stops_every_later_row | AssertionError: 3 != None |
| R18 | `gap_check.py` | `nt,·childExit=` [`child.returncod` → `Non`] `e,·artifacts=artifacts,·reason=s` | test_an_interrupt_lets_the_adapter_clean_up_and_stops_every_later_row | AssertionError: 3 != None |
| R19 | `gap_check.py` | `ne·=·deadline·` [`if·capability·!=·"test"·else·deadline·-…` → `+·10·**·9`] (nothing) | test_a_hung_row_is_stopped_and_no_later_row_is_dispatched | subprocess.TimeoutExpired: Command '['/us… |
| M1 | `gap_check.py` | `···if·limit·>·` [(nothing) → `2·*·`] `MEMORY_MAX_DEFAULT:` | test_a_memory_max_above_the_default_or_malformed_stops_before_any_child | AssertionError: 2 != 0 : exit 0 |
| M2 | `gap_check.py` | `match·=·re.` [`full` → (nothing)] `match(r"(\d+(?:\.\d+)?)([KMGT]?)` | test_a_memory_max_above_the_default_or_malformed_stops_before_any_child | AssertionError: 2 != 0 : exit 0 |
| M3 | `gap_check.py` | (nothing) [`····print(f"memory·cap·unavailable:·{re…` → (nothing)] (nothing) | test_a_cap_the_operation_cannot_establish_is_recorded_unavailable, test_without_systemd_run_the_operation_runs_uncapped_and_says_so_once | AssertionError: 1 != 0 : exit 0 |
| M4 | `gap_check.py` | `"-p",·"` [`MemorySwapMax=0",\n············"-p",·"` → (nothing)] `OOMPolicy=continue"` | test_the_operation_reruns_once_in_a_capped_scope_of_the_callers_slice | AssertionError: Lists differ: ['--u[88 ch… |
| M5 | `gap_check.py` | `·"--` [`expand-environment=no",·"--` → (nothing)] `"]` | test_the_operation_reruns_once_in_a_capped_scope_of_the_callers_slice | AssertionError: Lists differ: ['--u[116 c… |
| M6 | `gap_check.py` | `eturn·enforce(` [`min(target,·tightest)` → `target`] `,·ancestry)` | test_the_operation_reruns_once_in_a_capped_scope_of_the_callers_slice | AssertionError: Lists differ: ['--u[68 ch… |
| M7 | `gap_check.py` | `return·` [`next((directory.name·for·directory·in·a…` → `"app.slice"`] (nothing) | test_the_operation_reruns_once_in_a_capped_scope_of_the_callers_slice | AssertionError: Lists differ: ['--u[15 ch… |
| M8 | `gap_check.py` | `{slice_name}"]` [`·if·slice_name·!=·"app.slice"·else·[]` → (nothing)] (nothing) | test_a_caller_in_app_slice_or_outside_a_user_manager_keeps_the_default_placement | AssertionError: ['--slice=app.slice', '--… |
| M9 | `gap_check.py` | `····if·` [`limit·is·None·or·cgroup_number(leaf,·"m…` → `False`] `:` | test_a_cap_the_operation_cannot_establish_is_recorded_unavailable | TypeError: unsupported operand type(s) fo… |
| M10 | `gap_check.py` | `····if·` [`probe.returncode·!=·0` → `False`] `:` | test_a_cap_the_operation_cannot_establish_is_recorded_unavailable | AssertionError: Tuples differ: ('unavaila… |
| M11 | `gap_check.py` | (nothing) [`·and·cgroup_number(capping,·"memory.swa…` → (nothing)] `\n` | test_an_outer_scope_that_already_caps_the_run_is_inherited | AssertionError: 'enforced' != 'inherited' |
| M12 | `gap_check.py` | `··········and·` [`oom_policy_continues(capping)` → `True`] `):` | test_an_outer_scope_that_already_caps_the_run_is_inherited | AssertionError: ['systemctl', '--user', '… |
| M13 | `gap_check.py` | `f·(capping·and` [`·tightest·<=·target·and` → (nothing)] (nothing) | test_an_outer_scope_that_already_caps_the_run_is_inherited | AssertionError: 'enforced' != 'inherited' |
| M14 | `gap_check.py` | `ed·==·"help":·` [(nothing) → `memory_cap();·`] `print(HELP);·return·0` | test_help_and_capabilities_take_no_cap | AssertionError: Lists differ: [] != [['--… |
| M14b | `gap_check.py` | `\n············` [(nothing) → `memory_cap()\n············`] `return·print_capabilities` | test_help_and_capabilities_take_no_cap | AssertionError: Lists differ: [] != [['--… |
| M15 | `gap_check.py` | `········if·` [`before·is·None·or·after·is·None·or·afte…` → `Tru`] `e:` | test_a_test_row_derived_from_a_cap_hit_coverage_row_fails_the_same_way, test_an_oom_kill_during_a_row_fails_it_as_a_cap_hit_whatever_the_child_returned | AssertionError: 1 != 0 : exit 0 |
| M16 | `gap_check.py` | `····if·` [`coverage_row.get("memoryCapHit")` → `False`] `:` | test_a_test_row_derived_from_a_cap_hit_coverage_row_fails_the_same_way | KeyError: 'memoryCapHit' |
| M17 | `gap_check.py` | (nothing) [`············limit·=·f"configured·scope·…` → (nothing)] (nothing) | test_a_caller_in_app_slice_or_outside_a_user_manager_keeps_the_default_placement, test_a_cap_the_operation_cannot_establish_is_recorded_unavailable, test_a_memory_max_above_the_default_or_malformed_stops_before_any_child, test_a_test_row_derived_from_a_cap_hit_coverage_row_fails_the_same_way, test_an_oom_kill_during_a_row_fails_it_as_a_cap_hit_whatever_the_child_returned, test_an_outer_scope_that_already_caps_the_run_is_inherited, test_help_and_capabilities_take_no_cap, test_the_operation_reruns_once_in_a_capped_scope_of_the_callers_slice, test_without_systemd_run_the_operation_runs_uncapped_and_says_so_once | IndentationError: expected an indented bl… |
| V1 | `gap_check.py` | `····` [`if·"suiteVerdict"·not·in·stack["capabil…` → (nothing)] `return·False` | test_a_coverage_row_that_was_interrupted_or_never_ran_leaves_the_test_row_interrupted, test_a_verdict_the_report_does_not_establish_is_invalid, test_force_run_takes_the_test_verdict_from_the_one_coverage_run | AssertionError: Tuples differ: ('interrup… |
| V2 | `gap_check.py` | `·if·value·==·0` [`·and·finding·is·None` → (nothing)] `:` | test_force_run_takes_the_test_verdict_from_the_one_coverage_run | AssertionError: Tuples differ: ('failed',… |
| V3 | `gap_check.py` | `ack,·"test",·"` [`invali` → `passe`] `d",\n··················reason=f"` | test_a_verdict_the_report_does_not_establish_is_invalid | AssertionError: Tuples differ: ('invalid'… |
| V4 | `gap_check.py` | `····if·` [`type(value)·is·not·int` → `value·is·None`] `:\n········return·result(stack,·` | test_a_verdict_the_report_does_not_establish_is_invalid | AssertionError: Tuples differ: ('invalid'… |
| V5 | `gap_check.py` | `apability,·"in` [(nothing) → `valid"·if·deferred·and·capability·==·"t…`] `terrupted",·reason=reason)))` | test_a_coverage_row_that_was_interrupted_or_never_ran_leaves_the_test_row_interrupted | AssertionError: Tuples differ: ('interrup… |
| V6 | `gap_check.py` | `····if·` [`"suiteVerdict"·in·config·and·capability…` → `False`] `:` | test_a_suite_verdict_needs_one_required_artifact_and_a_coverage_row | AssertionError: 2 != 0 : exit 0 |
| V7 | `gap_check.py` | `["required"])·` [`!=` → `<`] `·1:` | test_a_suite_verdict_needs_one_required_artifact_and_a_coverage_row | AssertionError: 2 != 0 : exit 0 |
| V8 | `gap_check.py` | `path,·list)·or` [`·not·exit_path·or` → (nothing)] (nothing) | test_a_suite_verdict_needs_one_required_artifact_and_a_coverage_row | AssertionError: 2 != 0 : exit 0 |
| S1 | `sync_testing_example.py` | `·······return·` [`2` → `0`] (nothing) | test_check_exits_2_until_the_example_carries_the_canonical_bytes | AssertionError: Tuples differ: (2, 2, 0, … |
| S2 | `sync_testing_example.py` | `e.read_bytes()` [(nothing) → `.replace(b"\r\n",·b"\n")`] (nothing) | test_check_exits_2_until_the_example_carries_the_canonical_bytes | AssertionError: Tuples differ: (2, 2, 0, … |
| V9 | `gap_check.py` | `····if·` [`not·isinstance(findings,·list)·or` → `isinstance(findings,·list)·and`] `·not·all(isinstance(item,·dict)·` | test_a_verdict_the_report_does_not_establish_is_invalid | StopIteration |
| H2 | `gap_check.py` | `·······os.kill` [`pg` → (nothing)] `(child.pid,·signal.SIGINT)` | test_an_interrupt_lets_the_adapter_clean_up_and_stops_every_later_row | FileNotFoundError: [Errno 2] No such file… |
| H3 | `gap_check.py` | `·······os.kill` [`pg` → (nothing)] `(child.pid,·signal.SIGKILL)\n···` | test_a_hung_row_is_stopped_and_no_later_row_is_dispatched, test_an_adapter_that_ignores_the_interrupt_is_ended_after_the_cleanup_window | AssertionError: Tuples differ: (False, Fa… |
| H4 | `gap_check.py` | `\n············` [(nothing) → `(root·/·path).unlink(missing_ok=True)\n…`] `return·f"required·artifact` | test_a_required_artifact_must_be_created_or_refreshed_by_the_child | FileNotFoundError: [Errno 2] No such file… |
| H5 | `gap_check.py` | `·····digest·=·` [`hasher.digest()` → `None`] (nothing) | test_a_change_of_content_alone_or_of_metadata_alone_is_a_refresh, test_a_directory_artifact_is_compared_recursively | AssertionError: 'passed' != 'invalid' |
| H6 | `gap_check.py` | `info.st_size,·` [`info.st_mtime_ns,·` → (nothing)] `digest))` | test_a_change_of_content_alone_or_of_metadata_alone_is_a_refresh | AssertionError: 'passed' != 'invalid' |
| H7 | `gap_check.py` | `,·previous·in·` [`before.items()` → `list(before.items())[:1]`] `:\n········current·=·artifact_sn` | test_every_required_artifact_must_be_refreshed | AssertionError: Tuples differ: ('invalid'… |
| H10 | `gap_check.py` | `DS_MAXIMUM·=·1` [`8` → `7`] `00` | test_each_row_gets_a_fresh_1800_second_deadline_plus_30_of_cleanup | AssertionError: 692028.59383654 not great… |
| H11 | `gap_check.py` | `ic()·+·seconds` [`·+·CLEANUP_SECONDS` → (nothing)] (nothing) | test_each_row_gets_a_fresh_1800_second_deadline_plus_30_of_cleanup | AssertionError: 692110.163890692 not grea… |
| H12 | `gap_check.py` | `···deadline·=·` [`time.monotonic()·+·seconds·+·CLEANUP_SE…` → `FIRST.setdefault(0,·time.monotonic()·+·…`] (nothing) | test_each_row_gets_a_fresh_1800_second_deadline_plus_30_of_cleanup | AssertionError: 692152.347911536 not grea… |
| B5a | `gap_check.json` | `name":·"viewer` [(nothing) → `-renamed`] `"` | test_all_runs_each_stacks_declared_test_command, test_force_run_derives_each_test_verdict_from_the_declared_selectors, test_mutation_is_the_one_unavailable_capability, test_static_and_coverage_rows_run_the_adapter_and_require_its_summary | AssertionError: Lists differ: [('do[42 ch… |
| B5b | `gap_check.json` | `e",·"facts",·"` [`suite` → `child`] `_exit"]` | test_force_run_derives_each_test_verdict_from_the_declared_selectors | AssertionError: Tuples differ: ('passed',… |
| B5c | `gap_check.json` | `["` [`-u",·"` → (nothing)] `DynaDocs.Tests/coverage/run_test` | test_all_runs_each_stacks_declared_test_command | AssertionError: Lists differ: ['/usr/bin/… |
| B5d | `gap_check.json` | `son":·"Pending` [`·DYD-103` → (nothing)] `"}` | test_mutation_is_the_one_unavailable_capability | AssertionError: 'Pending DYD-103' != 'Pen… |
| B5e | `gap_check.json` | `,·"required":·` [(nothing) → `false},·{"path":·"DynaDocs.Tests/covera…`] `true}]` | test_static_and_coverage_rows_run_the_adapter_and_require_its_summary | AssertionError: 0 != 2 : exit 2 |
| B5f | `gap_check.py` | `ent·/·".git").` [`is_file()·or·(parent·/·".git/HEAD").is_…` → `exists`] `())` | test_outside_git_the_manifest_resolves_from_the_runners_folder | AssertionError: 0 != 1 : exit 1 |
| C10 | `gap_check.py` | `"dirty":·` [`bool(dirty.stdout)` → `True`] (nothing) | test_the_candidate_names_the_committed_head_and_a_clean_tree | AssertionError: {'commit': '2cb785864eaa3… |
| C11 | `gap_check.py` | `n·None,·None,·` [`config["reason"]` → `"unavailable"`] (nothing) | test_an_unavailable_capability_is_a_failed_closed_row_with_its_reason | AssertionError: Tuples differ: ('unavaila… |
| C12 | `gap-check.example.py` | `red·tests·and·` [`assurance·` → (nothing)] `gates·without·a·shell."""` | test_the_repository_example_is_the_canonical_runner | AssertionError: b'#!/[58 chars] and assur… |
| C16 | `gap_check.py` | `n·capabilities` [`·or·"coverage"·not·in·capabilities` → (nothing)] `:` | test_without_force_run_the_test_row_runs_its_own_suite | AssertionError: 0 != 130 : exit 130 |
| H5b | `gap_check.py` | `asher.digest()` [(nothing) → `·if·entry·!=·path·else·None`] (nothing) | test_a_change_of_content_alone_or_of_metadata_alone_is_a_refresh | AssertionError: 'passed' != 'invalid' |
