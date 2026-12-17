---
area: project
type: reference
---

# DYD-3376 - Plant table

The red-check record of [the facade and runner rebuild](./dyd-1741-test-tooling-facade.md). Each
Python plant is one exact source edit applied by a driver kept out of the repository
(`/tmp/dyd3376-plants/driver.py`). The driver ran the plant's test classes through a pristine copy of
the facade, so a plant in `gap_check.py` never ran its own tests. It recorded the failing tests, then
restored the bytes and killed any process left in a `dydo-facade-test-` folder. "RED" means a test the
**Reddens** column names failed. Every plant in `gap_check.py` also reddens
`test_the_repository_example_is_the_canonical_runner`, because the edit makes the canonical runner
differ from its derived copy; that is expected and is not what the row counts.

Runs: P1-M13 on `3860137`; M14-A10 on `730ff2e7`; V4, I8 and I14 after the rows that close them, on
`4d5b6a8a`. Each ran under `systemd-run --user --scope -p MemoryMax=8G -p MemorySwapMax=0`.

## Python plants (100, all red)

| Plant | File | Edit (from → to) | Reddens | Result |
|---|---|---|---|---|
| P1 | `gap_check.py` | `if parsed is None: print(HELP); return 2` → `if parsed is None: print(HELP); return 0` | bare_and_help | RED |
| P2 | `gap_check.py` | `if operation in ("test", "all"): return operation, "test"` → `if operation in ("test", "all"): return operation, "static" if operati…` | each_operation | RED |
| P3 | `gap_check.py` | `return [item for item in all_stacks if names is None or item["name"] i…` → `return sorted([item for item in all_stacks if names is None or item["n…` | each_operation | RED |
| P4 | `gap_check.py` | `argv += forwarded` → `argv += [" ".join(forwarded)] if forwarded else []` | forwards | RED |
| P5 | `gap_check.py` | `if operation != "test": raise ContractError("native arguments are only…` → `pass` | refuses | RED |
| P6 | `gap_check.py` | `print(DEPRECATED_COVERAGE_ALIAS, file=sys.stderr)` → `(removed)` | alias | RED |
| P7 | `gap_check.py` | `return "report", capability` → `return "gate", capability` | alias | RED |
| P8 | `gap_check.py` | `or any("{base}" in item and item != "{base}" for item in argv)` → `(removed)` | mutation_replaces | RED |
| P9 | `gap_check.py` | `return "force-run", CAPS[:3], None, None, []` → `return "force-run", CAPS, None, None, []` | force_run | RED |
| P10 | `gap_check.py` | `if state == "invalid": exit_code = 2` → `if state == "invalid": exit_code = 0` | capabilities_inspects | RED |
| P11 | `gap_check.py` | `f"run-{int(time.time() * 1000)}-` → `f"run-{int(time.time())}-` | result_record | RED |
| P12 | `gap_check.py` | `"dirty": bool(dirty.stdout)` → `"dirty": False` | result_record | RED |
| P13 | `gap_check.py` | `destination = contained(root, value) if not destination:` → `destination = (root / value).resolve() if not destination:` | destination_error | RED |
| P14 | `gap_check.py` | `if len(set(names)) != len(names): raise ContractError("duplicate stack…` → `(removed)` | destination_error | RED |
| P15 | `gap_check.py` | `if capability != "test" and not any(item["required"] for item in artif…` → `if False:` | row_local_defect | RED |
| R1 | `gap_check.py` | `if capability != "test" and child.returncode in (2, 130):` → `if capability != "test" and child.returncode in (130,):` | row_state_follows | RED |
| R2 | `gap_check.py` | `if capability != "test" and child.returncode in (2, 130):` → `if child.returncode in (2, 130):` | row_state_follows | RED |
| R3 | `gap_check.py` | `if current is None or current == previous:` → `if current is None:` | required_artifact, directory_artifact | RED |
| R4 | `gap_check.py` | `entries = [path, *sorted(path.rglob("*"))] if path.is_dir() else [path]` → `entries = [path]` | directory_artifact | RED |
| R5 | `gap_check.py` | `exit_code = 130 if interrupted else max((EXITS[row["state"]]` → `exit_code = 130 if interrupted else min((EXITS[row["state"]]` | aggregate | RED |
| R6 | `gap_check.py` | `if state != "configured": return result(stack, capability, state, reas…` → `if state == "invalid": raise ContractError(reason) if state != "config…` | row_local_defect | RED |
| R7 | `gap_check.py` | `and path and path.is_file() else ("invalid"` → `and path else ("invalid"` | isolation | RED |
| R8 | `gap_check.py` | `executable = (working_directory / executable).resolve()` → `executable = executable.resolve()` | argv_executable | RED |
| R9 | `gap_check.py` | `"PYTHON": sys.executable,` → `(removed)` | children_get | RED |
| R10 | `gap_check.py` | `os.environ.setdefault(names.get(name.upper(), name), value)` → `os.environ[names.get(name.upper(), name)] = value` | children_get | RED |
| R11 | `gap_check.py` | `EXECUTION_SECONDS_MAXIMUM = 1800` → `EXECUTION_SECONDS_MAXIMUM = 1700` | fresh_1800 | RED |
| R12 | `gap_check.py` | `deadline = time.monotonic() + seconds + CLEANUP_SECONDS` → `deadline = time.monotonic() + seconds` | fresh_1800 | RED |
| R13 | `gap_check.py` | `deadline = time.monotonic() + seconds + CLEANUP_SECONDS` → `deadline = FIRST.setdefault(0, time.monotonic() + seconds + CLEANUP_SE…` | fresh_1800 | RED |
| R14 | `gap_check.py` | `return cap.judged(current, before), current["state"] == "interrupted"` → `return cap.judged(current, before), False` | hung_row | RED |
| R15 | `gap_check.py` | `os.killpg(child.pid, signal.SIGKILL) except ProcessLookupError:` → `pass except ProcessLookupError:` | hung_row, ignores_the_interrupt | RED |
| R16 | `gap_check.py` | `os.killpg(child.pid, signal.SIGINT)` → `os.killpg(child.pid, signal.SIGKILL)` | lets_the_adapter_clean_up | RED |
| R17 | `gap_check.py` | `if interrupted or halted: break` → `if halted: break` | lets_the_adapter_clean_up | RED |
| R18 | `gap_check.py` | `return result(stack, capability, "interrupted", argv=argv, environment…` → `return result(stack, capability, "interrupted", argv=argv, environment…` | lets_the_adapter_clean_up | RED |
| R19 | `gap_check.py` | `execution_deadline = deadline if capability != "test" else deadline - …` → `execution_deadline = deadline + 10 ** 9` | hung_row | RED |
| M1 | `gap_check.py` | `if limit > MEMORY_MAX_DEFAULT:` → `if limit > 2 * MEMORY_MAX_DEFAULT:` | above_the_default | RED |
| M2 | `gap_check.py` | `match = re.fullmatch(r"(\d+(?:\.\d+)?)([KMGT]?)", text)` → `match = re.match(r"(\d+(?:\.\d+)?)([KMGT]?)", text)` | above_the_default | RED |
| M3 | `gap_check.py` | `print(f"memory cap unavailable: {reason}; this operation runs uncapped…` → `(removed)` | without_systemd_run, cannot_establish | RED |
| M4 | `gap_check.py` | `"-p", "MemorySwapMax=0", "-p", "OOMPolicy=continue"` → `"-p", "OOMPolicy=continue"` | reruns_once | RED |
| M5 | `gap_check.py` | `"--expand-environment=no", "--"]` → `"--"]` | reruns_once | RED |
| M6 | `gap_check.py` | `return enforce(min(target, tightest), ancestry)` → `return enforce(target, ancestry)` | reruns_once | RED |
| M7 | `gap_check.py` | `return next((directory.name for directory in ancestry[:manager] if dir…` → `return "app.slice"` | reruns_once | RED |
| M8 | `gap_check.py` | `slice_option = [f"--slice={slice_name}"] if slice_name != "app.slice" …` → `slice_option = [f"--slice={slice_name}"]` | default_placement | RED |
| M9 | `gap_check.py` | `if limit is None or cgroup_number(leaf, "memory.swap.max") != 0:` → `if False:` | cannot_establish | RED |
| M10 | `gap_check.py` | `if probe.returncode != 0:` → `if False:` | cannot_establish | RED |
| M11 | `gap_check.py` | `and cgroup_number(capping, "memory.swap.max") == 0` → `(removed)` | outer_scope | RED |
| M12 | `gap_check.py` | `and oom_policy_continues(capping)):` → `and True):` | outer_scope | RED |
| M13 | `gap_check.py` | `if (capping and tightest <= target and` → `if (capping and` | outer_scope | RED |
| M14 | `gap_check.py` | `if parsed == "help": print(HELP); return 0` → `if parsed == "help": memory_cap(); print(HELP); return 0` | help_and_capabilities | RED |
| M14b | `gap_check.py` | `if name == "capabilities": return print_capabilities` → `if name == "capabilities": memory_cap() return print_capabilities` | help_and_capabilities | RED |
| M15 | `gap_check.py` | `if before is None or after is None or after <= before:` → `if True:` | oom_kill, derived_from_a_cap_hit | RED |
| M16 | `gap_check.py` | `if coverage_row.get("memoryCapHit"):` → `if False:` | derived_from_a_cap_hit | RED |
| M17 | `gap_check.py` | `limit = f"configured scope limit {limit}; an enclosing slice budget ma…` → `(removed)` | oom_kill | RED |
| V1 | `gap_check.py` | `if "suiteVerdict" not in stack["capabilities"]["coverage"]: return Fal…` → `return False` | takes_the_test_verdict, never_ran | RED |
| V2 | `gap_check.py` | `if value == 0 and finding is None:` → `if value == 0:` | takes_the_test_verdict | RED |
| V3 | `gap_check.py` | `return result(stack, "test", "invalid", reason=f"suite verdict not est…` → `return result(stack, "test", "passed", reason=f"suite verdict not esta…` | does_not_establish | RED |
| V4 | `gap_check.py` | `if type(value) is not int: return result(stack, "test", "invalid", rea…` → `if value is None: return result(stack, "test", "invalid", reason=unrea…` | does_not_establish | RED |
| V5 | `gap_check.py` | `reason = INTERRUPTED_BEFORE_COVERAGE if deferred and capability == "te…` → `reason = INTERRUPTED_BEFORE_COVERAGE if deferred and capability == "te…` | never_ran | RED |
| V6 | `gap_check.py` | `if "suiteVerdict" in config and capability != "coverage":` → `if False:` | needs_one_required | RED |
| V7 | `gap_check.py` | `if sum(1 for item in artifacts if item["required"]) != 1:` → `if sum(1 for item in artifacts if item["required"]) < 1:` | needs_one_required | RED |
| V8 | `gap_check.py` | `if not isinstance(exit_path, list) or not exit_path or` → `if not isinstance(exit_path, list) or` | needs_one_required | RED |
| S1 | `sync_testing_example.py` | `print(f"derived runner differs: {target}") return 2` → `print(f"derived runner differs: {target}") return 0` | check_exits_2 | RED |
| S2 | `sync_testing_example.py` | `expected = source.read_bytes()` → `expected = source.read_bytes().replace(b"\r\n", b"\n")` | check_exits_2 | RED |
| I1 | `run_tests.py` | `copy_dirty_files(worktree)` → `(removed)` | working_state | RED |
| I2 | `run_tests.py` | `if "D" in status: dst.unlink(missing_ok=True)` → `if "D" in status: pass` | working_state | RED |
| I3 | `run_tests.py` | `write_worktree_marker(worktree)` → `(removed)` | marked_before | RED |
| I4 | `run_tests.py` | `materialize_skill_links(worktree)` → `(removed)` | materialized | RED |
| I5 | `run_tests.py` | `if (ROOT / relative).is_dir(): _mirror_host_skill_root(worktree, relat…` → `if (ROOT / relative).is_dir(): pass` | materialized | RED |
| I6 | `run_tests.py` | `return result.returncode finally: _end_run(job, worktree)` → `return result.returncode except Exception: raise else: _end_run(job, w…` | every_exit_path | RED |
| I7 | `run_tests.py` | `remove_worktree(worktree) def run_tests` → `pass def run_tests` | every_exit_path, interrupted_run | RED |
| I8 | `run_tests.py` | `end_descendants(job) reap_adopted(job)` → `reap_adopted(job)` | interrupted_run | RED |
| I9 | `run_tests.py` | `created = _read_worktree_marker(path) if created is None: return False` → `created = _read_worktree_marker(path) if created is None: created = da…` | prunes_only | RED |
| I10 | `run_tests.py` | `return (now - created).total_seconds() >= max_age_seconds` → `return (now - created).total_seconds() >= 0` | prunes_only | RED |
| I11 | `run_tests.py` | `max_age_seconds = _stale_worktree_max_age_seconds()` → `max_age_seconds = STALE_TEST_WORKTREE_SECONDS` | prunes_only | RED |
| I12 | `run_tests.py` | `env["SHELL"] = "dydo-test-no-shell"` → `(removed)` | no_shell_profile | RED |
| I13 | `run_tests.py` | `if not key.startswith("DYDO_")}` → `if True}` | no_shell_profile | RED |
| I14 | `run_tests.py` | `main(cap)` → `main(None)` | oom_kill_during_a_direct_run | RED |
| I15 | `run_tests.py` | `if not (path.name.startswith("dydo-test-") and path.is_relative_to(tem…` → `if not path.is_relative_to(temp_root):` | prunes_only | RED |
| C1 | `control_dydo.py` | `if scratch.exists(): shutil.rmtree(scratch)` → `if scratch.exists(): shutil.rmtree(scratch) shutil.rmtree(run / "evide…` | deletes_only_scratch | RED |
| C2 | `control_dydo.py` | `def inspect_tree(path): no_links(path)` → `def inspect_tree(path): return` | does_not_own | RED |
| C3 | `control_dydo.py` | `require(owner == {"schema": 1, "run": str(run), "checkout": str(ROOT)},` → `require(True,` | does_not_own | RED |
| C4 | `control_dydo.py` | `require(run.parent == RUNS.absolute() and re.fullmatch(r"[0-9a-f]{32}"…` → `require(re.fullmatch(r"[0-9a-f]{32}", run.name),` | does_not_own | RED |
| C5 | `control_dydo.py` | `require(run.parent == RUNS.absolute() and re.fullmatch(r"[0-9a-f]{32}"…` → `require(run.parent == RUNS.absolute(),` | does_not_own | RED |
| C6 | `control_dydo.py` | `with lock.open("x", encoding="utf-8") as handle:` → `with lock.open("w", encoding="utf-8") as handle:` | busy_run | RED |
| C7 | `control_dydo.py` | `require(result["cleanup_confirmed"], "Process cleanup unconfirmed; ret…` → `pass` | unconfirmed | RED |
| C8 | `control_dydo.py` | `require(state["candidate"] == candidate(run), "Candidate changed; laun…` → `(removed)` | changed_candidate | RED |
| C9 | `control_dydo.py` | `write_json(run / "evidence" / f"failure-{uuid.uuid4().hex}.json", {"er…` → `write_json(run / "evidence" / f"failure-{uuid.uuid4().hex}.json", {"er…` | changed_candidate | RED |
| A1 | `gate_adapter.py` | `temporary.write_text(encoded, encoding="utf-8")` → `temporary.write_text(encoded.replace(" ", " "), encoding="utf-8")` | identical_run_evidence | RED |
| A2 | `gate_adapter.py` | `inventory_relative = inventory.relative_to(run.parent.parent).as_posix…` → `inventory_relative = inventory.as_posix()` | identical_run_evidence | RED |
| A3 | `gate_adapter.py` | `exit_code = 1 # Failed tests` → `exit_code = exit_code # Failed tests` | only_on_its_failed_tests | RED |
| A4 | `gate_adapter.py` | `notes = {"notes": report.get("notes", [])} if gate == "coverage" else …` → `notes = {"notes": report.get("notes", [])}` | exit_code_is_0 | RED |
| A5 | `gate_adapter.py` | `"measurementComplete": not gaps and not notes.get("notes"),` → `"measurementComplete": not gaps,` | only_on_its_failed_tests | RED |
| A6 | `gate_run.py` | `if status == 'fail' and (not value['findings'] or value['errors']):` → `if False:` | must_agree | RED |
| A6b | `gate_run.py` | `if status == 'pass' and (value['findings'] or value['errors']):` → `if False:` | must_agree | RED |
| A6c | `gate_run.py` | `if status == 'error' and not value['errors']:` → `if False:` | must_agree | RED |
| A7 | `gate_adapter.py` | `os.O_WRONLY | os.O_CREAT | os.O_EXCL` → `os.O_WRONLY | os.O_CREAT` | surviving_publication_lock | RED |
| A8 | `gate_adapter.py` | `"resolved": extract(path.read_text(encoding="utf-8-sig"))} except REPO…` → `"resolved": extract(path.read_text(encoding="utf-8-sig"))} except OSEr…` | unreadable_or_malformed | RED |
| A9 | `gate_adapter.py` | `return {"path": relative, "sha256": _sha256(path),` → `return {"path": relative, "sha256": _sha256(path)[:8],` | names_its_lock | RED |
| A10 | `gate_adapter.py` | `"version": platform.python_version()}` → `"version": platform.python_version_tuple()[0]}` | interpreter_identities | RED |
| I16 | `run_tests.py` | `if rc == 2 and args.assurance_output:` → `if False:` | leaves_no_report | RED |
| V9 | `gap_check.py` | `if not isinstance(findings, list) or not all(isinstance(item, dict) fo…` → `if isinstance(findings, list) and not all(isinstance(item, dict) for i…` | does_not_establish | RED |

V4, I8 and I14 first stayed green, and each became a row:
- **V4** (a string exit no longer checked): every case still ended invalid on a later check. Row
  added: a string exit beside a failed-test finding must be invalid, not failed.
- **I8** (the run's other processes not ended): the stand-in suite had no child of its own. It now
  starts one, as `dotnet test` starts its test host, and the interrupt row checks both.
- **I14** (a direct run without the cap's finding): no row hit the cap during a direct run. Row
  added: `DirectRunCapHitTests`.

M14 first planted `memory_cap()` before request parsing. That loops: each rerun calls it twice, so
it reruns again. The fixture then leaked the facade past its timeout, and the plant driver timed
out after 900 s. Two fixes followed: the fixture kills a facade it timed out, and M14 and M14b plant
the cap into the help and capabilities paths alone.

## C# plants, `Commands/GapCheckCommand.cs`

Each ran `GapCheckProcessTests` through `run_tests.py` under the gate lock and the cap.

| Plant | Edit | Reddens | Result |
|---|---|---|---|
| G1 | the runner's working directory is the caller's, not the configuration's | StartsTheRunnerInTheConfigDirectory | RED |
| G2 | only the first caller argument is appended | StartsTheRunnerInTheConfigDirectory | RED |
| G3 | the exit code collapses to 0 or 1 | ExitsWithTheRunnersExitCode | RED |
| G4 | a start failure returns 1 | ConfigurationOrStartupFailure | RED |
| G5 | `Kill(entireProcessTree: false)` | Cancelled_EndsTheRunner | **GREEN, open** |
| G5b | no kill on cancel | Cancelled_EndsTheRunner | RED |
| G6 | a relative runner resolves from the caller's folder | StartsTheRunnerInTheConfigDirectory | RED |
| G7 | `LoadConfig` in place of `LoadConfigStrict` | ConfigurationOrStartupFailure | GREEN, equivalent |

- **G7 is equivalent.** An empty runner then fails on `runner[0]` with an `ArgumentOutOfRangeException`.
  That is an `ArgumentException`, which the command already turns into exit 2 before anything
  starts, so no input separates the two.
- **G5 is open.** The row's runner starts `sleep 600 &` and waits. A probe outside dydo showed that
  a SIGKILL of `sh` alone leaves the `sleep` running. Even so, with the plant, the `sleep` was gone
  when the row checked it. `run_tests.py`'s subreaper only reaps exited orphans, so it is not the
  cause, and the cause is not established. The row is red-checked by G5b. Whether it separates a tree
  kill from a plain kill is recorded as unproven.
