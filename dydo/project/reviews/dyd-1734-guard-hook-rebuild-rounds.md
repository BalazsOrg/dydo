---
area: project
type: reference
---

# DYD-1734 - Red checks by round

[Red-check record](./dyd-1734-guard-hook-rebuild.md#red-check-record) · [P01 to P58](./dyd-1734-guard-hook-rebuild-plants-01.md) · [P59 to P120 and reruns](./dyd-1734-guard-hook-rebuild-plants-02.md)

P47-P64 are the r1 fix's plants, one per blocker or should of DYD-1751 (B1 has two, B2 and B4
three and two), run by a second driver on the fix's working tree over `dcc9e4b39` in one capped,
gate-locked run. Each turned red exactly the rows added for its bug, none other: P47 the four CRLF
patch rows and the CRLF host-memory row; P48, the reviewer's `Trim(' ')` plant applied to both
trims, only the three protected CRLF rows, since `.env*` and a memory folder still match a path
with a trailing `\r` (P47 covers those); P49 the `~/.claude-personal2` row, P50 `{A}`, P51
`{A}-other`, P52 the relative target from `{X}`; P53 both new-file lanes, P54 both off-limits
lanes; P55 the shadowed row; P56 the two-Add row; P57 the `..` Read; P58 NotebookEdit; P59 the
two cd chains; P60 `dotnet run` and `dotnet run --project SomeApp`; P61 the configured-warn row;
P62 the `[]` row; P63 both `Write in src/` rows; P64 `.github/x.md`. No plant failed to build.
Every plant was restored by its bytes, and `git status` afterwards showed only the owned paths.

P65-P100 are the r2 fix's plants, for the four blockers DYD-1767 left open (B2, B3, B6, B12) and
the same-class sweep step 10 describes. A third driver ran each one against the whole area, not a
selection, on the fix's working tree over `02a34c1e5`, in one capped, gate-locked run of 195 rows.
Each run ended on failed tests; none failed to build. Every plant was restored by its bytes, and
`git status` afterwards showed only the owned paths. One row was dropped after the run: a worker
`Edit` of `dydo/index.md`, which repeated the `wkr-1` row of `NewFileNudge_RunsAfterTheTiers`.
P81, the only plant that reddened it, was rerun on the final 194 rows. The rows each plant turned
red, where "new" is a row the r2 fix added and "kept" one that was there before:

- **B2, each host-memory root DR 055 names and the file beside it.** P65 (the brief's plant) the
  new `~/.claude-personal2/agent-memory-local` and `{C}/agent-memory` rows. P66 (the brief's plant)
  the new must-allow `~/.claude/projects/p/session.jsonl`. P67 the two new `CLAUDE_CONFIG_DIR`
  rows. P68 the new `{U}` row, the `autoMemoryDirectory` of the user settings. P69 the kept `{A}`
  row, the local settings. P70 the new `CODEX_HOME`-unset case. P71 the new must-allow
  `{X}/sessions/rollout.jsonl` and the kept `{A}-other`. P72 the new `session.jsonl`. P73 the kept
  `Edit` and `Bash rm` of the project's `.claude/agent-memory`, and the new worker `Bash rm`. A
  write to `~/.claude/agent-memory*` matches both the profile check and the `.claude` segment check,
  so no single plant opens it; P65 and P73 each break one.
- **B3, the worker lane against the top-level one, for every write-target check.** P74 (the brief's
  plant) the new worker relative patch into `memories/` from `CODEX_HOME`. P75 that row and the new
  worker `Write`. P76 that row and the kept worker `RelativePatchTargetWithoutCwd`. P77 the new
  worker `Read` through `src/../`. P78 the new worker `Read` of `{X}/memories/secrets.json`. P79 the
  new worker `Write` and `Grep` of off-limits paths and the worker `..` row. P80 the worker `Grep`.
  P81 the kept worker row of `NewFileNudge_RunsAfterTheTiers`. P82 the new worker `Bash rm`. P83
  the five kept worker patch rows. P84 the two kept worker new-file rows.
- **B6, the patch target kinds.** The ordering proof covers the two kinds that create, Add and
  Move to, in both orders: P85 (the brief's plant) reddened the new Move-before-Add row, P86 the new
  Add-before-Move row, and P87 the kept two-Add row and both new ones. Update and Delete are not
  ordered; each has its own check that it never fires a new-file nudge, which P88 and P89 red. P90-P92
  reddened the new host-memory `Add File`, `Delete File` and `Move to` rows.
- **B12, the exception types the settings reads can throw.** Each reader catches its types in one
  shared handler. Each plant narrowed that handler to drop one type, and the row whose fixture
  throws that type went red. In the daily validation: P93 (the brief's plant) the new lone surrogate
  row, P94 the kept malformed row, P95 the new row with the file held open exclusively (an
  `IOException`), P96 the new row without read permission (an `UnauthorizedAccessException`, POSIX
  only, skipped on Windows). In the host-memory folders' own read of `autoMemoryDirectory`, whose
  fault would fail the guard open, the handler catches every type: P97 the new lone-surrogate,
  held-open and no-permission rows, P98 the new malformed, held-open and no-permission rows, P99
  the held-open row, P100 the no-permission row. The r3 fix replaced the held-open and
  no-permission fixtures and retired P96 and P100; see P101 onward.

P101-P105 are the r3 fix's plants, for the four Bugs DYD-1768 filed (DYD-1769 to DYD-1772). A
fourth driver ran each one against the whole area of 193 rows. It ran on the fix's working tree
over `a9b931560`, in one capped, gate-locked run. Each run ended on failed tests, and none failed
to build. Every plant was restored by its bytes, and `git status` afterwards showed only the owned
paths.

- **DYD-1772, the committed project settings.** P101 drops only `.claude/settings.json` from the
  settings the guard reads `autoMemoryDirectory` from. It reddened only the new `{P}/MEMORY.md`
  row.
- **DYD-1770, a read error on every runner.** The held-open and mode-`000` fixtures became one row
  in each reader, "settings that cannot be opened" (`MakeUnopenable`). Off Windows it is a symbolic
  link to itself. `File.Exists` is true, and every open fails with an `IOException` ("Too many
  levels of symbolic links"), for root too and whatever the locking mode. On Windows a handle with
  no sharing holds the file. Windows share modes are mandatory, and
  `DOTNET_SYSTEM_IO_DISABLEFILELOCKING` applies only to POSIX. The fixture asserts that the file
  exists and that a read throws. The daily-validation row also asserts the warning's "the file
  cannot be read", which only the read-error path prints.
  - P102 (P95's plant) reddened only the daily-validation row. P103 (P99's plant) reddened only the
    host-memory row.
  - P104 and P105 are the same plants run with `DOTNET_SYSTEM_IO_DISABLEFILELOCKING=1`. They are red
    on the same rows with the same first failure. With that variable set and no plant, the area is
    193/193 green.
  - The brief's directory fixture was not used, because it never reaches the error. Both readers
    check `File.Exists` first, which is false for a directory. The daily validation then reports a
    missing file, and the memory read returns nothing.
  - No portable fixture throws `UnauthorizedAccessException`: root reads a mode-`000` file, and a
    Windows ACL fixture would not exist on POSIX. So the two no-permission rows are dropped, P96
    and P100 retire, and `UnauthorizedAccessException` is no longer planted in either handler.
- **DYD-1769, a skip on Windows.** No row in the area skips on any platform. `SkippableTheory` and
  `Skip.If` are gone, and every "cannot be opened" row runs on Windows through its handle.
- **DYD-1771, the real Claude and Codex config.** `GuardHookCaseBase` now swaps the homes for every
  case (method step 11), and `GuardHookProcessTests` passes the same set to the process it spawns.
  Before the fix, this host's own `CLAUDE_CONFIG_DIR` (a `~/.claude-cliproxy` profile) reached
  every row outside the host-memory tests. Two hostile runs prove the isolation. Both profiles'
  settings name the temp root as `autoMemoryDirectory`:
  - Through `CLAUDE_CONFIG_DIR` and `CODEX_HOME`, with `GH_REPO=hostile-owner/elsewhere`: the old
    head failed 34 of 194 rows, and the fix's tree passed 193/193. The red rows were the patch,
    new-file and protected rows, whose paths sit under the temp root, and both PR body-file rows.
  - Through `HOME`'s `.claude/settings.json`, with `CLAUDE_CONFIG_DIR` and `CODEX_HOME` unset: the
    old head failed 32 of 194, and the fix's tree passed 193/193.
- **Reruns.** The isolation moved every host-memory row onto the case's scratch homes, so the
  driver reran r2's plants for those rows on the new tree. Each was red on the same rows as before:
  P65-P73, P90-P92, P93, P94, P97 and P98. P97 and P98 now redden their parse row and the "cannot
  be opened" row.

The r3 record listed three residuals here and said closing them needed product code. That was
wrong for the first two. The walk-up for `dydo.json` has no ceiling, but it stops at the nearest
file, so allocating every fixture where no `dydo.json` sits above it closes the gap from the test
side (method step 12). The PR-ready check's git call strips `GIT_*`, so `GIT_CEILING_DIRECTORIES`
cannot bound it, but a checkout inside the project can, since git finds it first. The r4 fix does
both. The third, `SHELL`, is in the hermeticity checklist.

P106-P109 are the r4 fix's plants, for DYD-1775 to DYD-1777, the Bugs and should DYD-1774 filed.
Each ran against the whole area under the hostile environment that exposes its bug, through the
driver described under the checklist. Each run ended on failed tests, and none failed to build.
Every plant was restored by its bytes, and `git status` afterwards showed only the owned paths.

These plants break the fixture, not the product, because each bug is the fixture's. Each plant
puts back the fixture's old behaviour, and its environment is the one that exposed the bug.
- **DYD-1775, the ancestor `dydo.json`.** P106 makes `FixtureRoot` ignore a `dydo.json` above the
  temp folder, so every fixture lands under Ra's foreign config. All 193 rows went red at setup and
  none in a row's answer. The 190 in-process rows failed the setup check, which names the foreign
  file. The 3 spawned cases failed their init assertion with `dydo init exited 2`. The hostile
  folder was unchanged after the run, and P106 had put the fixtures inside it, so every failed
  setup cleaned up after itself: the spawned constructors, `HostIsolation`, and the in-process
  projects. P107 also drops the setup check. 191 rows went red at the init assertion ("DynaDocs
  already initialized. Config found at: …/a/tmp/dydo.json"). The 2 rows that pass are the DYD-39
  rows that never run init, "no dydo.json" and "malformed dydo.json". The first walked up to the
  foreign config and wrote `foreign-dydo/_system/.local/last-validation` into the hostile folder,
  still green: r4's reproduction, which the setup check exists to stop.
- **DYD-1776, the ancestor checkout.** P108 puts back the old fixture, in which only the
  body-file rows got a checkout. Under Rb it reddened exactly the two inline-body rows: the deny row
  met "BLOCKED: This PR would not match the branch in your tree", and the allow row was refused.
- **DYD-1777, the interpolated settings.** P109 puts back the interpolated JSON. Under Rc it
  reddened exactly the `{A}`, `{P}` and `{U}` rows of `HostMemoryWrite_IsRefusedOnlyInAMemoryFolder`.
  Their settings no longer parsed, so the write was allowed.
- **The cleanup nit.** It changes no assertion. P106's unchanged listing proves the spawned
  constructor's and `HostIsolation`'s cleanup. `MakeUnopenable` now releases its Windows handle when
  a self-check throws. That branch runs only on Windows, and no plant can make its checks throw
  while the fixture works.

P110-P116b are the r5 fix's plants, for DYD-1779 and should DYD-1780, the Bug and should DYD-1778
filed. A fifth driver ran each one against the whole area of 205 rows, on the fix's working tree
over `e54bd2af9`, in one capped, gate-locked run. A plant marked `b` ran under the hostile
environment that shows the bug end to end; the others ran under a clean `TMPDIR`. Each run ended
on failed tests, and none failed to build. Every plant was restored by its bytes, and `git status`
afterwards showed only the owned paths. As in r4, each plant puts back the fixture's old behaviour.

- **DYD-1779, the symlinked `TMPDIR`.** P110 checks only the path as given, the r4 rule. It
  reddened only the "above the link's target" row of `TempFolderBelowADydoJson_FailsSetupNamingIt`.
  Under H1 (P110b), the second line held: 193 guard rows failed at the setup check, which named
  the foreign `dydo.json`. The 3 spawned cases are among them. The foreign project was unchanged.
- **DYD-1779, the fallback.** P111 puts back the r4 fallback: the folder above the highest
  `dydo.json`. It reddened all 4 rows of `TempFolderBelowADydoJson_FailsSetupNamingIt`. Under H2
  (P111b) it reproduced r5's run: all 205 rows tried to allocate in the read-only grandparent and
  threw `UnauthorizedAccessException`.
- **DYD-1779, the allocation on the real path.** P114 allocates on the path as given. It reddened
  the 4 linked rows of `CleanTempFolder_ResolvesToItsRealPath`. P115 follows a link only in the
  last folder, and it reddened only the "linked middle folder" row.
- **DYD-1779, `TMPDIR` left changed.** P112 drops the restore on a throw. It reddened only
  `FailedSetup_LeavesTheProcessAsItWas`: after the failed constructor, `TMPDIR` still named the
  fixture root. P113 drops the restore in the constructor body, and it reddened only
  `SucceededSetup_RestoresTheTempFolderBeforeTheCaseRuns`.
- **DYD-1780, the rewritten backslash.** P116 puts back the unconditional rewrite. It reddened only
  `HostScratch_IsTheFolderItAllocated_AndLeavesNothing`. Under H3 (P116b), 194 `dydo-host-*`
  folders leaked into the hostile temp folder, the reviewer's reproduction at full scale. The fix
  leaks none.

The sweep covered each of r5's three problems everywhere else in the area:
- **A path checked against what dydo resolves.** There are three checks: the root, the in-process
  setup check and the spawned setup check. All three now go through `FixtureRoot.ConfigsDeciding`,
  which walks both the path as given and its real path. The in-process check also walks the
  working directory dydo starts from. No other fixture compares a path with dydo's.
- **An allocation that could leave the temp area.** Each allocation goes through
  `FixtureRoot.CreateFolder` or the temp variable, under the root, and nowhere else. That covers
  the in-process project, the scratch homes, the spawned project and the proof scratch.
- **A process-wide value left changed by a failed setup.** The temp variable is restored on success
  and on a throw. The homes `HostIsolation` names are set only after their scratch folder exists,
  and only after the setup check has passed. Nothing after them can throw, which matters because
  xUnit 2 does not call `DisposeAsync` when `InitializeAsync` throws. The rows' own changes, the
  working directory and `CODEX_HOME`, are restored by `IntegrationTestBase.Dispose` and
  `DisposeAsync`. One residual sits outside the owned paths: `IntegrationTestBase`'s constructor
  clears `DYDO_WINDOW` before it sets the working directory, so a throw from that last statement
  would leave the variable cleared. The r5 record said that statement throws only if the folder
  the constructor has just created is gone. That was wrong, as r6 showed: under `umask 0111` the
  new folder has no execute bit, so entering it throws, and `DYDO_WINDOW` stays cleared. The code
  fix is DYD-1784, in Backlog. The r6 overload keeps the constructor's statements in their old
  order, so it neither fixes nor worsens this.

P117-P120 and P114r-P116r are the r6 fix's plants, for Bug DYD-1783 and r6's shoulds 1 and 3. A
sixth driver ran each one against the whole area of 206 rows, on the fix's working tree over
`cbca18765`, in one capped, gate-locked run. A plant marked `b` ran under H4 in the checklist. The others ran
under a clean `TMPDIR`. Each run ended on failed tests, and none failed to build. Every plant was
restored by its bytes, and `git status` afterwards showed only the owned paths. `r` marks an r5
plant rerun on a row whose layout or setup r6 changed.

- **DYD-1783, the filesystem root.** P117 removes the root check. It reddened exactly the 3 rows of
  `TempFolderAtTheFilesystemRoot_FailsSetupNamingIt`. Under H4 (P117b), every one of the 206 rows
  tried to allocate at `/`: 190 `/dydo-integration-test-*`, 3 `/dydo-host-*` and 13
  `/dydo-fixture-proof-*`. Each failed with `UnauthorizedAccessException` only because the run
  was not root. That is the reviewer's reproduction. With the check, H4 refuses all 206 rows
  before any allocation.
- **Should 1, the explicit root.** The decoy row points the process temp folder at a scratch
  folder, builds a case, and asserts three things: the project and the scratch homes sit directly
  in `FixtureRoot.Path`, and the temp variable is unchanged. P118 passes `Path.GetTempPath()` to
  the base constructor instead of the root. P119 does the same for `HostIsolation`. P120 puts a
  `TMPDIR` redirect back in the constructor. Each reddened only the decoy row, each on its own
  assertion.
- **Should 3 and the reruns.** P114r allocates on the path as given. It reddened the 4 linked rows
  of `CleanTempFolder_ResolvesToItsRealPath` and the 2 link rows of the root method, since the
  check judges the real path. It also reddened the decoy row: the root then keeps the temp
  folder's trailing separator. P115r reddened only the "linked middle folder" row. P116r reddened
  only `HostScratch_IsTheFolderItAllocated_AndLeavesNothing`, which now gets its parent through
  the constructor instead of a redirect. No plant can redden the removed "no link" row, since it
  has no link to resolve; P114 and P115 left it green in r5.

The sweep looked for any other way a fixture could be allocated outside a folder of its own under
a real temp folder:
- **Every allocation.** There are five: the in-process project, the scratch homes, the spawned
  project, the spawned homes and the proof scratch. Each one takes `FixtureRoot.Path`, or a folder
  created under it, as an explicit parent. The proof rows' own layouts sit under the proof scratch.
  No fixture reads `Path.GetTempPath()` except `FixtureRoot`, and no fixture sets the temp
  variable. The decoy row is the only exception, and it restores the variable in a `finally`.
- **The spawned cases.** `GuardHookProcessTests` builds `HostIsolation(FixtureRoot.Path)` in a
  field initializer, so a refused root fails there, before its project exists. Under H4 its 3
  rows failed with the root message.
- **The root check's input.** It judges the real path, after every link and `..`. P114r shows
  that a check on the path as given would miss both link rows.
- **Cleanup through a link.** The root rows leave a link to `/` in the proof scratch.
  `Directory.Delete(recursive: true)` removes a link and never its target. A probe on this host,
  a tree holding an absolute and a relative link to a folder with a sentinel file, kept the
  sentinel after the delete. The driver's `shutil.rmtree` and `os.walk` do not follow links
  either.
- **Left as it is.** A temp folder that does not exist yet is created, with its missing parents,
  by the first allocation. Those are the folders the runner named as its temp folder, both checks
  still apply to them, and r6 found the behaviour correct. A collision of the 8-hex-digit folder
  names would reuse a folder; the odds are negligible.

Gates on the r6 fix's tree, after the last plant was restored:
- Area: 206 passed, 0 failed, 0 skipped, 8 s, exit 0 (`run-1796275932864-711800b7`).
- Full suite: 4512 passed, 37 skipped (none in this area), 0 failed, 4549 total, 3 m 32 s, exit 0
  (`run-1796276019592-36a46c63`). That is r5's 4511 plus the one row r6 added; every other
  Integration test kept its parameterless base constructor.

[Continue to the hermeticity checklist](./dyd-1734-guard-hook-rebuild.md#the-hermeticity-checklist)
