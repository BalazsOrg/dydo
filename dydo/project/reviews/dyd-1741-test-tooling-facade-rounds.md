---
area: project
type: reference
---

# DYD-3376 - Review rounds

The fix record of [the facade and runner rebuild](./dyd-1741-test-tooling-facade.md): what each
failed review round found and how the branch closed it. The plants named here are in [the plant
record](./dyd-1741-test-tooling-facade-plants.md).

## Round 1 fix, Hop A

[DYD-3413](https://linear.app/bodnar-balazs/issue/DYD-3413) failed `bc682825` with ten blockers.
The map holder split the fix into three serial hops on this branch. Hop A merged `f0ba2c46` (`cc63dd95`)
and closed B1–B4, B7, B8 and the shoulds DYD-3417 and DYD-3418 in `5d1d81e6`:
- **B1.** Stand-in file actions are JSON, and each refuses a path outside the case's scratch
  folder. New rows: scratch folders named with `=` and a newline keep their sibling sentinels, and
  a write outside is refused (plant H1).
- **B2.** The C# runner script names only fixed relative files. The project folder is `it's a b`,
  beside sentinels, and one row checks they are untouched.
- **B3.** The cancel row detaches the `sleep`'s streams and reads liveness before any drain. It
  bounds the stderr read and cleans up on readiness failure. G5 (a plain kill) is now red, apart
  from G5b. The runner's interrupt row reads liveness before its own cleanup kill (H9).
- **B4.** New rows for a null executable and a null argument. Every malformed row has a working
  runner beside it. G7 (`LoadConfig`) is now red.
- **B7.** Interrupt and escalation rows give the adapter a second process-group member (H2, H3).
  The stale-evidence row checks the old bytes and inode before any refresh (H4). New rows cover new
  content under unchanged times (H5), a touch alone (H6) and a missing second artifact (H7).
- **B8.** The DYD-2499 row requires a message naming a failed measurement or collection and no
  report (H8, separate from I16).
- **DYD-3417.** The facade runs in its own session. Teardown kills every owned pid, checked by its
  command line, and reaps with a bound.
- **DYD-3418.** Each row's deadline is checked against the interval from the previous child's end,
  or the facade's launch, to its own child's start. H10–H12 replant the shortened, cleanup-less and
  shared deadlines.

Plants on `5d1d81e6`: H1–H12 red; C# G1–G7 and G5b all red. Area: 70 Python tests and 18 C# rows,
all green. Hop B (B5, B6, B9) and Hop C (B10, the plant table re-record and full reruns) follow.

## Round 1 fix, Hop B

Hop B closed B5, B6 and B9 in `e5bd0b7a` and the commit after it.
- **B5** (`test_shipped_manifest.py`). The real facade and the real `gap_check.json` are copied to
  their own place in a scratch repository. Every executable they name is a logging stand-in:
  `run_tests.py`, `gate_adapter.py`, `node`, `pnpm`, and one unittest file. The rows check, against
  the spec's Declared rows table:
  - each stack's test command and isolation;
  - each static and coverage row's adapter command and required summary;
  - each derived test verdict, at the table's selectors, passing and failing;
  - the unavailable mutation rows.

  A further row runs a facade outside any repository: its root is its own folder, and an empty
  `.git` folder above it names no repository. That row skips by name when a repository sits above
  the temp folder. Plants B5a–B5f are red.
- **B6** (`test_adapter_main.py`). The seam is the one recorded on DYD-3376: the adapter imports its
  collectors by name from its own folder. A scratch copy of `gate_adapter.py` with the real modules
  its publication uses, beside stand-in collector modules, runs as a process with a sentinel
  variable in its environment. The rows check:
  - the summary name, and identical bytes at `assurance/run-<32 hex>/report.json`;
  - the inventory reference;
  - ordered native commands with run-relative streams and their hashes, carrying only the supplied
    environment, and no sentinel anywhere in the summary;
  - `APPDATA`, and `NUGET_PACKAGES` defaulted unless the caller set it;
  - collector status, artifacts and exits 0, 1 and 2;
  - the installed interpreter's hash;
  - a lock collision: exit 2, no summary, and the run report kept;
  - the inherited-stream wrapper row of a coverage run.

  Plants B6a–B6j are red.
- **B9** (`test_verify_dydo_driver.py`). A ready run is valid in every check: the candidate as
  committed, a built `dydo.dll` its state records, the mock Git folder, the hook, the generated
  hashes, and a stand-in `dotnet` that prints a version. Its twin exits 0 after running the
  candidate's `--version`. Each changed input is refused before the candidate runs: three candidate
  changes, a rebuilt and an added artifact, no Git folder, no hook, a changed generated file. A
  failing `--version` fails Doctor after it ran. Plants D1–D6 are red. D3 first stayed green: the
  hook row's settings edit also changed a generated hash, so the fixture check refused first. That
  row now records the hookless settings as generated.

Area after Hop B: 83 Python tests and 18 C# rows, all green.

## Round 1 fix, Hop C

- **B10.** The plant record was re-recorded from fresh runs of every plant on `10740bf6` and `844d63ea`. It
  covers 143 Python plants and 9 C# plants, and each row names its edit (the changed span only, with
  spaces shown), its failing tests and its first failing assertion. A per-test index shows that every
  one of the 83 Python test methods and every C# method is reddened by at least one plant. New
  plants closed the paths round 1 listed: C10 (clean HEAD), C11 (unavailable reason), C14 (exit
  propagation), C15 (build-server defaults), C16 (a test row deferred without `--force-run`), C17
  (the Doctor twin refused), C18 (a direct run without the cap), C12 and C13 (the example copy and
  the B1 parsing bug). Also G8 (B2's interpolated runner path).
- **The hosted Windows job** (`python-tests (windows-latest)`, run 50059570216 on `10740bf6`) failed
  for two reasons, both in test code:
  - the fixture-safety rows name folders with a newline, which Windows forbids, and failed in
    `mkdir`. They now skip off Linux by name (16 Dec ruling);
  - two adapter-summary rows wrote fixtures in text mode, so Windows wrote CRLF and the hashes
    differed. They now write bytes and hold on every platform.

  Fixed in `844d63ea`.
- **Static gate.** The canonical Python static gate (`gap_check.py gate static --stack python`,
  with `.static-gates/python` provisioned from the lock) passes on the final tree with every area
  file in its inventory. C# analyzers run in the build, with warnings as errors.

## Round 2 fix

[DYD-3430](https://linear.app/bodnar-balazs/issue/DYD-3430) failed `b638dea4` with three blockers.
`2eed03e9` merged `ae39b3cc`, and `bf2c9166` and `3fa67cd6` close the blockers:
- **B3.** The runner's interrupt row waits for the runner, with its output going to a file instead
  of a pipe, and reads liveness before any cleanup. Readiness and signalling sit inside the cleanup
  scope. Both the suite's grandchild and the adapter group's second member have their streams
  detached, so no survivor holds a pipe. I8 and H9 now fail on the liveness assertion. H2 fails on
  the member's missing cleanup marker, and H3 on the member's liveness.
- **B7.** The content-only row writes equal-length bytes, then checks that size, inode and times
  are unchanged. H5b, a digest dropped for a standalone file only, reddens it.
- **B10.** Each plant row now carries its first failing test's own exception line, and each edit
  shows the context after it. G9 (a bare runner resolved under the configuration folder) reddens
  `GapCheck_ResolvesABareOrAbsoluteRunner`, so every C# method has a plant.
- **DYD-3417.** Teardown recognises its processes by the `CHILD_SCRATCH` marker in their
  environment. A row proves a bounded teardown with no survivor, red-checked by H13.
- **DYD-3431.** The viewer and statechart mutation rows must give their own reason.

On `3fa67cd6`:
- 145 Python and 10 C# plants red, M17 among them in error (see round 3);
- the area's 84 Python tests and 18 C# rows are green;
- the six hostile runs behave as recorded;
- the Python static gate passes;
- the full .NET suite, through `run_tests.py` under the gate lock and the cap, reports
  `Passed: 4787, Skipped: 39, Failed: 0`, 6 m 17 s.

## Round 3 fix

[DYD-3443](https://linear.app/bodnar-balazs/issue/DYD-3443) failed `07f407de` with one blocker:
plant M17 deleted the only statement under `if self.cgroup:`. The copied facade then did not
compile, and its `IndentationError` counted as red for all nine memory-cap rows. M17 now replaces
that statement with `pass`, keeping the hit and dropping only the Linux finding's scope-limit
wording. It reddens the cap-hit row alone, on that text. The plant driver now marks any run that
reports a `SyntaxError` or `IndentationError` as COMPILE, and none of the 145 does. With M17
corrected, all 145 Python plants are red, and every one of the 84 Python methods still has one. The
round's should DYD-3445 is folded in: historical runs are labelled by revision. The other two
shoulds, DYD-3431 and DYD-3444, do not overlap the blocker and stay on their tickets.
