---
area: project
type: reference
---

# DYD-3379 - The platform selection and statechart tooling tests, rebuilt from the spec

[DYD-3379](https://linear.app/bodnar-balazs/issue/DYD-3379), part 4 of
[DYD-3329](https://linear.app/bodnar-balazs/issue/DYD-3329) under
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), on base `46f490ded`
(`origin/feature/dydo-4-0-0`). It copies the method in
[DYD-1734's record](./dyd-1734-guard-hook-rebuild.md). This record is the author's; it claims no
independent review. The plant table is in [the companion record](./dyd-1741-test-tooling-platforms-plants.md).

## Scope after the re-cut

The map holder re-cut part 4 on DYD-3379 to the standard library. The Python platform union moved to
[DYD-3389](https://linear.app/bodnar-balazs/issue/DYD-3389) and the statechart union to
[DYD-3390](https://linear.app/bodnar-balazs/issue/DYD-3390), since rebuilding their partitions needs
coverage.py or the TypeScript walker, whose installs are held. What remains:
- the .NET, Python and statechart platform selections and their partitions;
- the .NET union at its command line;
- the Windows statechart run;
- the statechart TLC helper build.

Only branches Linux reaches are tested; no Windows plant or proof (16 Dec ruling). Every selection row
reads a fixture map, never the live `dotnet-platforms.json`, `python-platforms.json` or
`statechart-platforms.json`.

## What ran

1. **Wipe.** `b6b3a624b` deletes `test_dotnet_platform.py`, `test_statechart_windows_tests.py` and
   `test_statechart_java_build.py`. The trap pass read them at `46f490ded`.
2. **Boundary cases.** `bec55a71e` adds five test files and a fixture module under
   `DynaDocs.Tests/coverage/tests/`. Rows drive:
   - the command lines of `dotnet_platform.py` (the union), `statechart_windows_tests.py` and `build.py`;
   - the adapter's .NET and Python coverage rows up to the point a selection stops them;
   - the selection modules' public functions, which the adapter, the campaign and release validation call.

   Expected values come from the spec text; messages the spec does not word are not asserted.
3. **Tags.** Each method's docstring carries one `Job:`, true of every row: `contract:` cites the
   spec source, `trap:` names the bug.
4. **Red check.** 61 plants, all RED; see the companion record.

## Behaviours and where they are tested

| Spec source | Behaviour | Method |
|---|---|---|
| coverage-tools-platforms.md | a .NET selection pinning LF-normalized SHA-256 loads on both platforms, from an LF or a CRLF checkout | `LoadingTests.test_a_reviewed_selection_loads_on_both_platforms_and_from_a_crlf_checkout` |
| coverage-tools-platforms.md | a missing or drifted selection, a Windows test entry without its reason, or a test not fully qualified, stops the .NET row before its campaign starts | `test_a_selection_that_cannot_be_trusted_stops_the_row_before_its_campaign_starts` |
| coverage-tools-platforms.md | an unsupported platform is refused | `test_an_unsupported_platform_is_refused` |
| coverage-tools-platforms.md | a selected Windows test is declared exactly once, in its class | `WindowsTestDiscoveryTests` (2) |
| coverage-tools-platforms.md | points go to the member whose emitted body owns them, a lambda body included; a branch follows its origin line | `PartitionTests.test_every_point_goes_to_the_platform_of_the_member_whose_emitted_body_owns_it` |
| coverage-tools-platforms.md | the receipt holds source and selection hashes | `test_the_receipt_pins_the_source_and_the_selection` |
| coverage-tools-platforms.md | a named member missing from the compiled sources, or a source outside them, fails when the join is scoped | `test_a_named_member_the_compiled_sources_lack_fails_when_the_join_is_scoped` |
| coverage-tools-platforms.md | the Windows selected run: pass count; a skip, failure or missing test is failed tests; an unselected test or a disagreeing summary is refused | `SelectedRunTests` (3) |
| DYD-1738 (release validation in `release.yml`) | the whole-suite TRX proves each declared Windows case ran and passed | `ReleaseValidationTests` (2) |
| coverage-tools-platforms.md | the .NET union rebuilds the denominator without a suite and combines matching portions | `DotnetUnionTests.test_two_portions_that_hold_exactly_their_platforms_points_combine` |
| coverage-tools-platforms.md | a portion that is not its platform's share, a missing Windows test count, a Linux one, or another selection, is a note | `test_a_portion_that_is_not_its_platforms_share_is_a_note` |
| coverage-tools-platforms.md | a denominator that cannot be rebuilt, or one both reports differ from, is a note | `test_a_denominator_that_cannot_be_rebuilt_is_a_note`, `test_a_portion_whose_denominator_differs_from_the_rebuilt_one_is_a_note` |
| testing-measurements.md, coverage-tools-platforms.md | Python: a named callable is Windows's, every unnamed point and module Linux's; the module body splits by line; a CRLF checkout pins the same source | `PythonPartitionTests` (3) |
| coverage-tools-platforms.md | Python: drift, a missing callable, a module outside the inventory and an unsupported platform are refused, and the row stops before its suite | `PythonPartitionTests` (2) |
| coverage-tools-statics.md | statechart: a declared callable and its nested bodies are Windows's, the rest Linux's; the receipt pins sources and owners | `StatechartPartitionTests` (2) |
| coverage-tools-statics.md | statechart: drift, a missing callable, a module not measured and an unsupported platform are refused | `test_a_map_that_does_not_match_the_measured_sources_is_refused` |
| coverage-tools-statics.md | Linux runs the full package suite | `test_linux_runs_the_full_package_suite` |
| coverage-tools-statics.md | Windows runs the map's files in the package, filtered to its exact names; each must appear once and pass with no skip | `WindowsStatechartRunTests` (3) |
| DYD-1737 | node's own failure stays red; no report proves nothing | `test_a_failed_node_run_or_a_missing_report_fails_the_run` |
| java/readme.md | verified inputs build the two-class jar and its receipt after two fresh builds; builds that differ, or differ from the sealed identity, publish nothing | `StatechartHelperBuildTests` (3) |
| java/readme.md | only absolute, disjoint, new owned paths; every input verified against the lock before javac runs | `StatechartHelperBuildTests` (2) |

## Traps

Ported as boundary rows, each tagged `trap:` — **DYD-415**, the helper build:
- a JDK archive unlike its pin is never executed;
- the extracted JDK is checked member by member: a traversal member, a link escaping the root, javac
  changed after packing, and, new here, a file not in the archive;
- only the pinned Adoptium 21.0.8+9 release builds the helper, by vendor and, new here, by version.

Carried as contract rows, since the spec now states them:
- **DYD-1737:** the Windows statechart run by name.
- **DYD-1738:** release validation's whole-suite TRX, and CI's selected run refusing undeclared or
  skipped tests.

Dropped: none. Every old row's bug has a new row. The old statechart rows injected node as a Python
function; the new ones put a stand-in `node` on PATH and run the command line.

## Out of area

| Rows | Goes to |
|---|---|
| The Python platform union (`python_platform.verify_union` and its source partition) | DYD-3389 |
| The statechart union (`statechart_platform.verify_union`) | DYD-3390 |
| `test_coverage_metric.py`'s `test_a_skipped_selected_windows_statechart_test_fails_the_row` and `test_a_statechart_module_the_platform_scope_drops_is_still_noted` | kept for DYD-3390. Both go through the TypeScript coverage row, whose exits the 17 Dec ruling gives to the JS and TS leaf; the second also needs the statechart denominator (node). |
| The refusals every union shares (a foreign or dirty commit) in `coverage_union.py` | DYD-3390 |
| `windows_job.py` | nothing here. Its `validate` requires Windows CPython 3.14, and the spec gives it no Linux promise; the C# campaign's spec (part 3) owns it. |
| The Windows statechart run's rows on a Windows runner | skipped there: the stand-in `node` is a script started through its shebang. The old rows injected node as a function and ran on Windows CI too. |
| Windows-only call sites: the .NET row's `discover_windows_tests` call, the statechart row's Windows verdict, and `build.py`'s non-Linux refusal | not exercised (16 Dec ruling) |

## Findings

1. **Bug [DYD-3399](https://linear.app/bodnar-balazs/issue/DYD-3399):** `statechart_windows_tests.py`
   accepts a TAP report an earlier run left at its path when node writes none.
2. **Docs nit:** coverage-tools-platforms.md says `python-platforms.json` has three mixed-source entries.
   The live map has four (`owned_process.py` is the fourth).
3. **Checks the spec does not name.** These are second guards found by plants the area first survived:
   - The .NET scope also refuses a selection that names no measured Windows point. It caught P13's and
     P14's plants until those rows gained a second Windows source and a second named member.
   - The selected run's summary and its TRX both carry a skip. P15 needed a skip only the summary counts.
   - `build.py` guards a traversal member three times (the name, the resolved path, the file check).
     B10 plants the resolved-path check, which alone catches the link escape.
4. Statechart's missing-name verdict is failed tests and its repeated-name verdict a defect. The
   command line exits nonzero for both; only the TypeScript coverage row (DYD-3390) tells them apart.

## Hermeticity

`platform_fixtures.Scratch` gives every case its own temp folder, refused when it resolves to the
filesystem root or holds the path separator. Every child process gets an environment built from
nothing but the runner's PATH, behind the stand-ins' folder:
- a scratch `HOME` and `TMPDIR`;
- `LANG=C.UTF-8`;
- an empty `GIT_CONFIG_GLOBAL`, with `GIT_CONFIG_NOSYSTEM=1`;
- no `BASH_ENV`, `ENV`, XDG, `GIT_*`, `PYTHON*`, proxy, `CLASSPATH` or `JAVA_TOOL_OPTIONS` from the runner.

Fixture git also passes an empty `core.hooksPath`. Children run Python with `-E -s`, the stand-ins with
`-I`. No row runs the full suite, downloads anything or takes the gate lock.

| Input | Read by | Control |
|---|---|---|
| `HOME`, `XDG_CONFIG_HOME`, git's global and system config, `GIT_DIR`, `GIT_WORK_TREE`, `GIT_INDEX_FILE` | fixture git; the union's `git rev-parse`/`status` | not passed; scratch `HOME`, empty global config, system config off, empty hooks path |
| `BASH_ENV`, `ENV` | shells | not passed; no row starts a shell |
| `PYTHONPATH` and the user site | child Python | not passed, and `-E -s` |
| `CLASSPATH`, `JAVA_TOOL_OPTIONS` | the stand-in JDK, via build.py's child | not passed |
| `TMPDIR` | the fixtures' allocation | read once by `tempfile`, resolved; children get a scratch one |
| `PATH` | which `git` and Python run | the runner's, behind the stand-ins' folder, which must not hold `:` |
| The live selection maps | the selection modules | never read; each fixture writes its own |

**Hostile run** on `bec55a71e`. The driver is kept out of the repository; its folder is
`/var/tmp/dyd3379-hostile`. The test process ran with:
- `HOME` and `XDG_CONFIG_HOME` holding a git config with failing marker hooks, `gpgsign` and a hostile
  default branch;
- `GIT_DIR` and `GIT_WORK_TREE` naming a foreign repository, and a hostile `GIT_INDEX_FILE`;
- `BASH_ENV` and `ENV` writing a marker;
- proxies, `CLASSPATH`, `JAVA_TOOL_OPTIONS`;
- `TMPDIR` set to `we"ird tmp é`.

The area passed 38 of 38, and a SHA-256 listing of the hostile folder before and after differed in
nothing.

**Control.** The same run, with the child environment planted to inherit the runner's, failed 4 rows.
Their fixture commits ran the hostile hooks and wrote a commit into the foreign repository.

## Refusals

None this ticket. The earlier stops in this session are on DYD-3377 and DYD-3389. One read-only `cd`
outside the worktree did not persist; the read was redone with literal paths.

## Counts and times

| | Files | Rows | Run time |
|---|---|---|---|
| Old area at `46f490ded` | 3 | 16 | 0.55 s |
| New area at `bec55a71e` | 5, plus `platform_fixtures.py` | 38 | 2.8 to 3.7 s |

Runner: `python3.14 -m unittest discover -s DynaDocs.Tests/coverage/tests -p 'test_[dps][olt]*_[pswh]*.py'`
under `systemd-run --user --scope -p MemoryMax=4G -p MemorySwapMax=0`. The pattern selects exactly the
five new files.

**Whole Python test row, once.** The same discover with `-p 'test_*.py'`, on `bec55a71e`: 105 run,
7 failures and 2 errors. On an export of the base `46f490ded`, 83 run with the same 9 failing rows.
They live in `test_coverage_metric.py` and `test_c8_campaign_dumps.py`, which this ticket does not
touch, and need coverage.py or the coverage package's node modules. Neither is installed on this host;
the installs are held on DYD-3389 and DYD-3390. 105 = 83 - 16 + 38.

No .NET code changed, so no .NET suite ran.
