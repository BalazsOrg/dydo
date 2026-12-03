---
area: project
type: reference
---

# DYD-1734 - The guard-hook tests, rebuilt from the spec

[DYD-1734](https://linear.app/bodnar-balazs/issue/DYD-1734) on base
`b8b423ae7b705f51701cee6de28be53fced6bd71`. This record is the author's; it claims no
independent review. The worked example for rebuilding a test area under the DYD-1722 rulings. Copy the method for the
next guard areas; the counts and times are at the end.

## The rule it applies

A test stays only if a realistic boundary test would not go red for the same bug, and the bug
happens in practice. Resolution is no reason to keep a test (Balazs, DYD-1722). So nothing old is
migrated: the area is rebuilt from the spec at its boundary, and an old test survives only as a
*ported trap*, a new boundary case carrying the bug's exact input.

## The method, as it ran

1. **Spec → behaviour list.** Read the area's spec, not its tests: `dydo/understand/guard-system-hook.md`,
   `-paths.md`, `-nudges.md`, `-enforcement.md`, `dydo/reference/dydo-commands-core.md` (`dydo guard`),
   `dydo/reference/configuration.md` (Nudges), `dydo/files-off-limits.md`, DR 041/045/055. The
   captain's 16-row list was the acceptance. Reading the spec against it found one promised
   behaviour the list missed (a new-file nudge runs after the path tiers); it became one case.
2. **Boundary cases.** Every case drives `dydo guard` from outside, the answer read from the exit
   code, stdout and stderr, plus file state where the behaviour is state (DYD-39). The entry points,
   as they are: the in-process cases send hook JSON on stdin through `GuardWithStdinAsync`. The
   daily-validation report and throttle cases add `--host claude`; the three DYD-39 rows send a
   plain `Bash("git status")` without it, since where the guard writes its state does not depend on
   the host. Three cases spawn the built CLI
   (`dotnet dydo.dll guard`): one allow with `--host claude`, one deny, and the DYD-675 `@'…'@`
   trap. Two cases use the CLI argument mode, which the spec keeps for diagnostics: the `cli` row of
   `OutsidePreToolUse` (`--action edit --path .env`, in-process) and the spawned DYD-675 case
   (`--command`). Cases that share a
   shape are `[Theory]` rows; a row's expected value comes from the spec text, never from the code.
   A shared base (`Integration/GuardHook/GuardHookCaseBase.cs`) builds payloads and edits
   `dydo.json`; the cases append to the `dydo.json` init wrote, so the shipped nudges stay live.
3. **Tags.** Each method carries one `[Trait("Job", ...)]` true of every row: `contract:` cites
   the doc or DR, `trap:` names the bug. A method mixing a contract and a trap row says both.
4. **Trap pass.** Read every old file for bugs a boundary case must carry. Ported as boundary
   cases: LC-1021, DYD-39, DYD-386, DYD-396 (two), DYD-406 GS-03, DYD-431 A-02/A-02b, DYD-499/503,
   DYD-501, DYD-675, DYD-881 (the must-allow twin). Dropped: the Windows UNC rows (never observed,
   ruled out), the unit tests of `HookInputExtensions`, and the "command warn's pass let a new-file
   warn through" row: since markers are keyed by the command, the two can no longer collide, so the
   bug cannot happen. The reason given for the unit tests, that the boundary patch rows go red for
   the same bugs, was wrong: r1's CRLF plant and patch-order plant left the area green. Their bugs
   now have boundary rows (CRLF variants of the deny patch rows; a two-Add patch whose first target
   fills `$1`).
5. **Green.** All new cases green on the code as it is.
6. **Red check, scripted.** One driver (kept out of the repo) holds a list of plants: an exact
   source edit, the tests it should redden. For each it applies the edit, runs those tests through
   the facade under the memory cap, records the output, and restores the bytes. Traps plant the
   original bug where it is known (the DYD-881 line reverted, the DYD-503 marker without the
   command, warns before hard blocks for DYD-386). 46 plants, every one red for the reason its
   tag names; record below. Two lessons: `TreatWarningsAsErrors` with IDE0051/IDE0060 turns a
   plant that orphans a member into a build error, so keep the member referenced
   (`x.Length < 0 && Member(x)`); and check each red log for a test failure, not a compile error.
7. **Delete.** Whole files, since every case in them was on the audit list; the build's
   IDE0051 found no orphaned helper. Live references followed: the Windows CI job's exact class
   list, one harness comment.
8. **Green again, then the full suite once.**
9. **Plant the regressions the boundary suite may miss, before review.** Before review, plant each
   real regression whose deleted row the boundary suite may miss. That includes the must-deny
   variants and the must-allow twins of the rows the rebuild kept. A plant the area survives
   becomes a row, red-checked with that plant. A deleted row whose bug cannot happen, or that tests
   another area, needs no plant; the cut table below says where those went. The trap pass alone was
   not enough, and two reviews showed why:
   - **r1** (DYD-1751) failed the first candidate with 12 blockers. Each came from a deleted row:
     the reviewer broke the code it guarded and watched the area stay green. The trap pass had read
     the old tests for named bugs. It missed the must-deny variants of rows it kept (a CRLF patch, a
     named `~/.claude*` profile, a `notebook_path`, a `..` in `file_path`, a relative patch target
     into host memory) and the must-allow twins (`dotnet run`, a folder beside the
     `autoMemoryDirectory`). The r1 fix planted each blocker (P47-P64).
   - **r2** (DYD-1767) failed the r1 fix with 4 of those 12 still open. The reviewer planted the
     same bugs on a second code path, and the area stayed green: the `agent-memory*` match of a
     named profile where r1 planted only its `projects/*/memory`, the worker lane's host-memory
     check where r1 planted the top-level one, targets grouped by kind where r1 sorted them by path,
     and the `InvalidOperationException` of a lone surrogate escape where r1 planted only a
     non-object root.
10. **Plant every code path a behaviour has, not only one.** r2's lesson. A behaviour runs on
    several paths, and a plant on one proves nothing about the others. Plant each path:
    - the worker lane (a call carrying `agent_id`) as well as the top-level one, for every check;
    - each exception type a read can throw. Each reader catches its types in one shared handler,
      so each plant narrows that handler to drop one type, and a row with a fixture that throws
      that type must go red;
    - each root or folder the spec names, and the file beside each one that must pass;
    - each kind a list mixes, in the way the spec reads it. The first created target fills a
      nudge's capture, so the ordering proof covers the two kinds that create, Add and Move to, in
      both orders. Update and Delete never create, so each has its own row that must not fire.
      Host memory refuses every kind, so Add, Delete and Move to each have a row.
    The r2 fix did this for the four open blockers (P65-P100): one plant per path, and a row
    wherever the area stayed green.
11. **Make every fixture deterministic and hermetic.** r3's lesson (DYD-1768). A row must give
    the same answer on every runner, for every user, on every platform. Three r2 fixtures did not:
    - **Root.** A mode-`000` file is readable by root (`CAP_DAC_OVERRIDE`), so the row's read
      error never happened.
    - **Locking.** An exclusive lock on POSIX is advisory, and
      `DOTNET_SYSTEM_IO_DISABLEFILELOCKING=1` turns it off.
    - **The developer's home.** Rows outside the host-memory tests read the real
      `CLAUDE_CONFIG_DIR` (or `~/.claude/settings.json`), `GH_REPO` and git's config.

    So:
    - **Swap every home in the shared base.** `GuardHookCaseBase` gives every case a scratch
      `HOME`, `CLAUDE_CONFIG_DIR` and `CODEX_HOME`, and clears `XDG_CONFIG_HOME`, `GH_REPO` and
      every `GIT_*` variable (`HostIsolation`). The three spawned cases get the same set.
    - **Prove the isolation with a hostile run.** Run the area under a profile that would flip
      rows, and show it stays green.
    - **Let a fixture that must fail a read check itself.** The file exists, and reading it
      throws. The row also asserts the text that only the error path prints, where there is one.
    - **Prefer one fixture for every platform.** A platform skip in a class a CI job selects is a
      failure: `guard-windows` fails on any outcome other than `Passed`. Where no portable fixture
      exists, choose the fixture per platform, so the row still runs and passes everywhere.
12. **Allocate every fixture where nothing above it decides a row.** r4's lesson (DYD-1774). The
    r3 fix swapped the homes, but a folder above the temp folder still changed outcomes:
    - **An ancestor `dydo.json`.** dydo finds its config by walking up from the working directory,
      with no ceiling. With `{"structure":{"root":"foreign-dydo"}}` in `TMPDIR`, 93 of 193 rows
      failed: `dydo init` refused the project (exit 2), the three spawned cases included. The daily
      validation also wrote `foreign-dydo/_system/.local/last-validation` above the fixture.
    - **An ancestor git checkout.** With `TMPDIR` inside a checkout, both inline PR-body rows met
      the PR-ready check of that checkout.
    - **A legal path character.** A `TMPDIR` holding `"` made the interpolated settings fixtures
      invalid JSON.

    So:
    - **Allocate under a clean root, and refuse any other.** `FixtureRoot` is the temp folder's
      real path, with every symbolic link in every component followed. When a `dydo.json` sits at
      or above that real path, or at or above the path as given, setup fails loudly: "a dydo.json
      at `<path>` sits above the temp folder; run the tests with a TMPDIR outside any dydo
      project". No fixture is ever allocated outside the temp folder. Every in-process project,
      scratch home and spawned project is created under the real path. This needs no product
      change: the walk-up stops at the nearest `dydo.json`, so a project with none above it finds
      only its own, and a case run outside any project finds none. Step 13 says why the r4 fix's
      fallback was replaced.
    - **Fail at setup, never in a row.** `FixtureRoot` refuses a polluted temp folder before
      anything is set or allocated. `GuardHookCaseBase.InitializeAsync` then asserts that no
      `dydo.json` sits at or above the case's project, or the working directory dydo walks from, on
      either's real path. The shared `InitProjectAsync` asserts that init succeeded. The spawned
      constructor makes the same project check and asserts its init too, and cleans up when it
      fails.
    - **Give every row whose answer git decides its own checkout.** All four PR-body rows run in a pushed
      checkout inside the project, which git finds first. That also bounds the PR-ready check's
      isolated git call, which strips every `GIT_*` variable and so would ignore a
      `GIT_CEILING_DIRECTORIES`. The only other row whose command could reach git is the spawned
      DYD-675 row, and it never does. Its `git push --force origin main` is refused as `Force push`
      by the dangerous-pattern check, which runs before the merge-route check and its git lookup
      (`Commands/GuardCommand.cs:639`). No checkout above it can change the row.
    - **Serialize every fixture file.** A settings file is built with `JsonObject`, never by
      interpolating a path into JSON text.
    - **Prove it with a hostile-environment driver.** It runs the area under each hostile
      environment and diffs a listing of the hostile folders; see the checklist below.
13. **Check the path the product resolves, and refuse rather than fall back.** r5's lesson
    (DYD-1778). The r4 fix checked the temp folder's path as given. When a `dydo.json` sat above
    it, the fix moved the fixtures to the folder above the highest one. Both halves failed:
    - **A symbolic link.** With `TMPDIR` a link into `foreign-project/tmp`, the fixture walked the
      link's own ancestry. dydo, whose working directory is the real path, walked the foreign
      project's. The "no dydo.json" row wrote `foreign-project/foreign-dydo/_system/.local/last-validation`.
    - **The fallback.** The folder above the highest `dydo.json` lies outside the temp area. It is
      `/` when `/tmp/dydo.json` exists. With a read-only grandparent, every row threw
      `UnauthorizedAccessException`.
    - **A failed setup.** `TMPDIR` was set in a field initializer and restored in the constructor
      body. A base constructor that throws never reaches that body, and xUnit disposes no instance
      whose constructor threw, so `TMPDIR` stayed changed.
    - **A legal path character, again.** `HostIsolation` rewrote `\` to `/` after allocation. Off
      Windows a backslash is a filename character, so the homes landed in a sibling tree and six
      scratch folders leaked (DYD-1780).

    So:
    - **Resolve what the product resolves.** Follow every link in every component, and check both
      walks: the path as given, which dydo walks on Windows, and the real path, which it walks
      elsewhere.
    - **Never move a fixture somewhere the runner did not offer.** A polluted temp folder is the
      runner's to fix. Setup names the file and stops, before anything is set or allocated.
    - **Restore every process-wide value on every failure path.** The constructor body restores
      `TMPDIR`. Failing that, the first exception thrown on the thread while it is in force restores
      it. The homes are set only after their scratch folder exists, and the setup check runs before
      either. Step 14 replaced the `TMPDIR` redirect: the root is now passed, not set.
    - **Normalise a separator only where it is one.** `HostIsolation` keeps the allocated path off
      Windows.
    - **Prove a fixture where the area cannot.** Every area row runs under the one temp folder, so
      `GuardHookFixtureTests` builds each layout itself, under a scratch folder of the clean root:
      - a `dydo.json` in the temp folder, above it, above a link's target and above the link;
      - links in the last folder and in a middle one, relative, chained and up a level;
      - a setup that throws and one that succeeds;
      - a backslash in a POSIX path.

      These 12 rows are the only area rows that test a fixture rather than the guard. Each is
      tagged as the trap of the fixture bug it carries. Step 14 re-derived them.
14. **Pass the root explicitly, and refuse the filesystem root.** r6's lesson (DYD-1782). Two
    holes were left:
    - **The filesystem root.** The r5 fix refused a temp folder below a `dydo.json`, but not the
      root itself. With `/var/tmp` a link to `/`, `FixtureRoot` resolved to `/`. On a runner that
      runs as root, setup would have created `/dydo-integration-test-*`, `/dydo-host-*` and
      `/dydo-e2e-guard-*` (DYD-1783).
    - **A process-wide redirect.** The r5 fix pointed `TMPDIR` at the root while the base
      constructor allocated. The constructor body restored it, or else the first exception on the
      thread. A caught exception on that thread restored it early, and the next allocation landed
      under the ambient temp folder. An exception on another thread left the redirect in force.

    So:
    - **Refuse a root after resolving.** `FixtureRoot.Resolve` fails when the real path has no
      parent: `/` off Windows, a drive or a UNC share on Windows. The message is "the temp folder
      resolves to the filesystem root `<path>`; run the tests with a TMPDIR that is a real
      folder". The check runs before anything is set or allocated. Every in-process, spawned and
      proof fixture gets its root through it.
    - **Pass the root, never redirect the process.** `IntegrationTestBase` and
      `GuardHookTestBase` each gained a constructor that takes the parent folder of `TestDir`.
      Their parameterless constructors are unchanged for every other caller. `GuardHookCaseBase`
      passes `FixtureRoot.Path`, and `HostIsolation` takes its parent the same way. A refused temp
      folder throws in the constructor argument, before any base constructor runs, so no variable
      has been set. Nothing sets `TMPDIR` or `TMP` any more, so nothing needs restoring and no
      `FirstChanceException` handler exists.
    - **Give every fixture row a job that a plant shows.** `GuardHookFixtureTests` now holds 13
      rows:
      - four with a `dydo.json` above the temp folder;
      - three at the root: the root itself, a link to it, and a relative link that climbs past it;
      - four linked temp folders that must resolve to their real path;
      - one case built while the process temp folder points at a decoy;
      - the backslash row.

      r5's "no link" row could not tell the path as given from the real one, so it is gone. r5's
      two setup rows guarded the redirect, which is gone too; the decoy row replaces them.

## Out of area, and where each cut goes

Q8 kept this rebuild to the hook itself and left deep bash reading to the guard-shell rebuild. These
deleted rows test another area. They are not carried here, and each area's rebuild (DYD-1741)
decides them under the same rule.

| Deleted rows at `b8b423ae7` | What they test | Goes to |
|---|---|---|
| `GuardCommandTests.RealLaunch_MeetsItsNudge` (10 rows), and the `LaunchWordsInTextACommandReads_MeetNoNudge` rows beyond the five kept | which launch words a command nudge sees (DYD-406) | guard-shell |
| `GuardIntegrationTests.Guard_IndirectDydo_IsBlocked` forms such as `npx -q`, `npx --yes`, `dotnet tool run`, `bash -c`, `sh -c`, `python3`, `py`; `Guard_IndirectDydo_FalsePositiveSafety` rows other than `dotnet run`; `Guard_ChainedIndirectDydo_StillCaught` | how the shipped indirect-dydo patterns read a command line | guard-shell |
| `GuardIntegrationTests.Guard_ProtectedPath_BashMutatingOperationBlocked`: `mv dydo/index.md gone.md`, `cp permissive.md dydo/files-off-limits.md`, `cp dydo/index.md backup.md` | which file operations the bash analyzer extracts (move away, copy out) | guard-shell |
| `GuardIntegrationTests.Guard_GitStashAndMerge_NotBlocked`, `Guard_OtherGitCommands_NotBlocked` | git commands the shell rules pass | guard-shell |
| `GuardA02bProofTests`: the closed-backtick here-strings after `cat`, around `rm dydo/index.md` and around `echo x > dydo.json`, and the `git push origin main` form | the shell reader on here-string backtick substitutions (DYD-431 A-02b) | guard-shell |
| `GuardWarnOrderTests.HardBlock_WithAMatchingWarn_*` rows for the worker refusal, the dangerous-command rule, the bypass rule, a protected and a host-memory shell op, and the cd chain | the DYD-386 order for each further hard-block kind; this area keeps it for a block nudge, the off-limits tier and a new-file block | guard-shell |
| `GuardWarnOrderTests.ModeSet_WithAHardBlock_NeitherArmsNorSpendsAnyWarn` | the mode-set reminder under a hard block, with `permission_mode` | mode-set |
| `GuardAtCommandTests` CLI rows, and `GuardAtCommandProcessTests` rows beyond the spawned `--command` here-string | the CLI argument parser on text starting with `@` (DYD-675) | DYD-1741 (CLI) |
| `GuardIntegrationTests` argument-mode rows (`GuardAsync("edit", …)`, `Guard_CommandOption_*`) | the diagnostic `--action`/`--path`/`--command` mode | DYD-1741 (CLI) |
| `ClaudeGuardWiringTests.FreshInitWithClaude_ValidatesWithoutClaudeWarning`, `FreshInitWithoutClaude_ValidatesWithoutClaudeSettings`, `RejoiningClaude_ClearsTheReportedMissingGuard`, and the `claude-guard-wiring.feature` scenario | `dydo validate` on Claude settings after init and rejoin | validate; the fresh-init twin is still covered by `ValidateCommandTests` |
| `ClaudeGuardWiringTests.MalformedSettings_WarnWithoutThrowing_AndJoinRefusesThem` | `dydo init claude --join` refusing malformed settings | DYD-1741 (init) |

The Windows UNC rows of `GuardCommandTests` did not move: Q9 ruled them out.

## Counts and times

Same runner, `gap_check.py test --stack dotnet -- --filter <area>`, this host, 2026-12-03.

| | Cases (rows) | Test duration | Wall (facade) |
|---|---|---|---|
| Old area | 288 (281 passed, 7 skipped) in 14 classes + 1 scenario | 13 s | 23 s |
| New area | 46 methods, 138 rows | 6 s | 20 s |
| New area after the r1 fix | 48 methods, 168 rows | 5 s | 20 s |
| New area after the r2 fix | 50 methods, 194 rows | 5 s | 17 s |
| New area after the r3 fix | 50 methods, 193 rows | 7 s | 21 s |
| New area after the r5 fix | 55 methods, 205 rows (193 guard rows, 12 fixture rows) | 5 s | 20 s |
| New area after the r6 fix | 55 methods, 206 rows (193 guard rows, 13 fixture rows) | 6 s | 20 s |

The r1 fix added 30 rows for DYD-1751's twelve blockers and two of its shoulds, all but two of them
on methods that existed; the two new methods are the cd-chain refusal and the `dotnet run` twin.
The full suite on the fix's tree: 4474 passed, 37 skipped, 0 failed, 3 m 46 s test duration, 238 s
wall, exit 0.

The r2 fix added 26 rows for DYD-1767's four open blockers and their same-class sweep. Two are new
methods: Codex memory with `CODEX_HOME` unset, and a host-memory write while the Claude settings
cannot be read. The rest sit on existing methods, several of which gained an optional agent-id
column for the worker lane. The full suite on the fix's tree: 4500 passed, 37 skipped, 0 failed,
3 m 14 s test duration, exit 0.

The r3 fix closed DYD-1768's four Bugs in fixtures, not rows. It added one row, the committed
project settings' `autoMemoryDirectory`. It merged the held-open and mode-`000` rows of the two
unreadable-settings methods into one "cannot be opened" row each. The area went from 194 rows to
193, none skipped on any platform. It also added `HostIsolation`, the scratch homes every case
gets. The full suite on the fix's tree: 4499 passed, 37 skipped (none in this area), 0 failed,
4 m 8 s test duration, exit 0.

The r4 fix closed DYD-1774's two blockers, its should and its nit in fixtures. It added no row
and removed none: the area stays 50 methods and 193 rows. It added `FixtureRoot`, the clean root
every fixture is allocated under (method step 12). The full suite on the fix's tree: 4499 passed,
37 skipped (none in this area), 0 failed, 3 m 51 s test duration, exit 0.

The r5 fix closed DYD-1779, should DYD-1780 and r5's record nit in fixtures. It changed no guard
row. It added `GuardHookFixtureTests`, 5 methods and 12 rows that prove the fixtures under the
layouts no single runner shows (method step 13). The area is 55 methods and 205 rows. The full
suite on the fix's tree: 4511 passed, 37 skipped (none in this area), 0 failed, 4 m 2 s test
duration, exit 0.

The r6 fix closed DYD-1783 and r6's shoulds 1 and 3 in fixtures, and corrected r6's should 2 in
this record. It changed no guard row. `GuardHookFixtureTests` keeps 5 methods and goes from 12 to
13 rows (method step 14):
- three rows refuse the filesystem root;
- the "no link" row is gone;
- the two setup rows became one decoy row.

The area is 55 methods and 206 rows. The base-class overload sits under every Integration test,
so the full suite ran too; its result is below the r6 plants.

## Red-check record

Each plant ran `python3.14 DynaDocs.Tests/coverage/gap_check.py test --stack dotnet -- --filter
<the tests selected>` under the memory cap, on `cdcf82349` (P46 on `a49a6a988`). The label names
the break; the exact old and new text of every plant is in the driver posted on DYD-1734. Below:
the tests selected, where it was planted, the red run's summary line and its first failure. Every plant was restored by its bytes; the green re-run after the last one passed 138/138.
An allowed call where a deny is due shows as a `JsonReaderException`: the deny assertion parses an
empty stdout.

| Plant | Tests selected | Planted in | Red run | First failure |
|---|---|---|---|---|
| P01-lc1021-exit2 | GuardHookAnswerTests.Refusal_IsExitZeroWithOneAsciiDenyObject, GuardHookProcessTests.RefusedCall_ExitsZeroWithOneDenyDecision | `Commands/GuardCommand.Refusal.cs` | Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 322 ms | Assert.Equal() Failure: Values differ |
| P02-non-ascii-reason | GuardHookAnswerTests.Refusal_IsExitZeroWithOneAsciiDenyObject | `Commands/GuardCommand.Refusal.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 133 ms | Assert.All() Failure: 1 out of 268 items in the collection did not pass. |
| P03-deny-everywhere | GuardHookAnswerTests.OutsidePreToolUse | `Commands/GuardCommand.Refusal.cs` | Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 113 ms | exit 0, stdout: {"hookSpecificOutput":{"hookEventName":"PreToolUse","permissionDecision":"deny","permissionDecisionReason":"BLOCKED: Path is off-limits to all a |
| P04-plan-mode-open | GuardHookAnswerTests.PlanModeTools_AreRefused | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 105 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P05-agent-notice-gone | GuardHookAnswerTests.AgentTool_PassesWithANotice | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 76 ms | Assert.StartsWith() Failure: String start does not match |
| P06-configured-offlimits-off | GuardHookPathTierTests.OffLimitsPath_IsRefusedForEveryOperation, GuardHookPathTierTests.OffLimitsMatching_IgnoresCase | `Services/OffLimitsService.cs` | Failed!  - Failed:     8, Passed:     1, Skipped:     0, Total:     9, Duration: 680 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P07-hardcoded-system-gone | GuardHookPathTierTests.DydoSystemState_IsOffLimitsWithAnEmptyOffLimitsFile | `Services/OffLimitsService.cs` | Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 135 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P08-case-sensitive-globs | GuardHookPathTierTests.OffLimitsMatching_IgnoresCase | `Utils/GlobMatcher.cs` | Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 212 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P09-whitelist-lifts-hardcoded | GuardHookPathTierTests.Whitelist_LiftsOnlyConfiguredPatterns | `Services/OffLimitsService.cs` | Failed!  - Failed:     1, Passed:     2, Skipped:     0, Total:     3, Duration: 101 ms | Assert.Equal() Failure: Strings differ |
| P10-whitelist-ignored | GuardHookPathTierTests.Whitelist_LiftsOnlyConfiguredPatterns | `Services/OffLimitsService.cs` | Failed!  - Failed:     1, Passed:     2, Skipped:     0, Total:     3, Duration: 95 ms | Assert.Equal() Failure: Strings differ |
| P11-protected-binds-reads | GuardHookPathTierTests.ProtectedFile_IsReadable | `Commands/GuardCommand.cs`; `Commands/GuardCommand.cs` | Failed!  - Failed:     4, Passed:     0, Skipped:     0, Total:     4, Duration: 814 ms | Expected an allowed call but got exit 0. |
| P12-protected-tier-off | GuardHookPathTierTests.ProtectedFile_FileToolWrite_IsRefused, GuardHookPathTierTests.ProtectedFile_ShellMutation_IsRefused | `Services/OffLimitsService.cs` | Failed!  - Failed:    10, Passed:     0, Skipped:     0, Total:    10, Duration: 855 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P13-lane-check-on-every-caller | GuardHookPathTierTests.DydoCommandRewritingAProtectedFile_Passes | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     1, Skipped:     0, Total:     2, Duration: 370 ms | Expected an allowed call but got exit 0. |
| P14-inline-interpreter-rule-gone | GuardHookPathTierTests.InlineInterpreterCode_IsRefused | `Services/BashCommandAnalyzer.cs` | Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 691 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P15-stdin-python-rule-gone | GuardHookPathTierTests.PythonProgramOnStdin_IsRefused | `Services/BashCommandAnalyzer.cs` | Failed!  - Failed:     3, Passed:     1, Skipped:     0, Total:     4, Duration: 562 ms | Assert.Equal() Failure: Strings differ |
| P16-host-memory-unseen | GuardHookPathTierTests.HostMemoryWrite_IsRefused | `Commands/GuardCommand.cs` | Failed!  - Failed:     4, Passed:     0, Skipped:     0, Total:     4, Duration: 570 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P17-host-memory-reads-closed | GuardHookPathTierTests.HostMemoryRead_Passes | `Commands/GuardCommand.cs`; `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     1, Skipped:     0, Total:     3, Duration: 466 ms | Expected an allowed call but got exit 0. |
| P18-patch-add-only | GuardHookWriteTargetTests.PatchTarget_IsJudgedByItsKind | `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:     2, Skipped:     0, Total:     5, Duration: 231 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P19-patch-delete-always-refused | GuardHookWriteTargetTests.PatchOfOrdinaryFiles_Passes | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 148 ms | Expected an allowed call but got exit 0. |
| P20-patch-cwd-ignored | GuardHookWriteTargetTests.RelativePatchTarget_ResolvesAgainstTheHookCwd | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 120 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P21-DYD396-body-read-as-header | GuardHookWriteTargetTests.PatchBodyLineQuotingAHeader_IsNoTarget | `Models/HookInputExtensions.cs` | Failed!  - Failed:     1, Passed:     2, Skipped:     0, Total:     3, Duration: 171 ms | Expected an allowed call but got exit 0. |
| P22-DYD396-no-cwd-unresolved | GuardHookWriteTargetTests.RelativePatchTargetWithoutCwd_ResolvesAgainstTheProcessDirectory | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 189 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P23-patch-add-move-never-create | GuardHookWriteTargetTests.NewFileNudge_FiresOnlyOnAFileAWriteToolCreates | `Models/HookInputExtensions.cs` | Failed!  - Failed:     2, Passed:     7, Skipped:     0, Total:     9, Duration: 533 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P24-new-file-warn-as-block | GuardHookWriteTargetTests.NewFileWarn_BlocksTheFirstWrite_AndPassesTheRetry | `Commands/GuardCommand.NewFileNudges.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 162 ms | Expected an allowed call but got exit 0. |
| P25-notice-blocks | GuardHookWriteTargetTests.NewMarkdownOutsideDydo_PassesWithANotice, GuardHookNudgeTests.NudgeSeverity_DecidesEveryTry | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     6, Skipped:     0, Total:     8, Duration: 725 ms | Expected an allowed call but got exit 0. |
| P26-warn-never-spent | GuardHookNudgeTests.NudgeSeverity_DecidesEveryTry, GuardHookNudgeTests.WarnRetry_PassesOnlyTheSameCommand | `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:     4, Skipped:     0, Total:     7, Duration: 1 s | Assert.Equal() Failure: Strings differ |
| P27-DYD503-marker-ignores-command | GuardHookNudgeTests.WarnRetry_PassesOnlyTheSameCommand, GuardHookNudgeTests.InstallWarn_ADifferentInstallAfterAWarn_IsWarnedToo | `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:     2, Skipped:     0, Total:     5, Duration: 1 s | Assert.Equal() Failure: Collections differ |
| P28-marker-whitespace-exact | GuardHookNudgeTests.WarnRetry_PassesOnlyTheSameCommand | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     2, Skipped:     0, Total:     4, Duration: 1 s | Assert.Equal() Failure: Values differ |
| P29-only-first-warn-armed | GuardHookNudgeTests.TwoWarnsOnOneCall_PassTogether_AndSpendTogether | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 515 ms | Assert.Contains() Failure: Sub-string not found |
| P30-DYD386-warn-before-hard-blocks | GuardHookNudgeTests.HardBlock_NeitherArmsNorSpendsTheWarnOnTheSameCall | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 475 ms | try 1: BLOCKED: Warning A |
| P31-DYD406-every-match-counts | GuardHookNudgeTests.LaunchWordsInTextACommandReads_MeetNoNudge | `Commands/GuardCommand.cs` | Failed!  - Failed:     4, Passed:     1, Skipped:     0, Total:     5, Duration: 674 ms | Assert.Equal() Failure: Strings differ |
| P32-body-file-unread | GuardHookNudgeTests.ReviewBlock_WarnsAPullRequestWithoutAnIndependentReview | `Commands/GuardCommand.PrReady.cs` | Failed!  - Failed:     1, Passed:     3, Skipped:     0, Total:     4, Duration: 740 ms | Assert.Equal() Failure: Strings differ |
| P33-install-nudge-notice | GuardHookNudgeTests.InstallNudge_WarnsAnInstall_NotARestore | `Services/ConfigFactory.cs` | Failed!  - Failed:     3, Passed:     3, Skipped:     0, Total:     6, Duration: 612 ms | Assert.Equal() Failure: Strings differ |
| P34-system-nudges-not-pinned | GuardHookNudgeTests.IndirectDydo_IsBlockedOnEveryTry | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     1, Skipped:     0, Total:     3, Duration: 425 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P35-mode-set-unseen | GuardHookNudgeTests.ModeSet_IsWarnedOncePerCommand | `Commands/GuardCommand.ModeSet.cs`; `Commands/GuardCommand.ModeSet.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 382 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P36-worker-allowlist-shrunk | GuardHookCallerTests.WorkerLane_AllowedDydoCommand_Passes | `Commands/GuardCommand.WorkerLane.cs` | Failed!  - Failed:     2, Passed:     2, Skipped:     0, Total:     4, Duration: 409 ms | Expected an allowed call but got exit 0. |
| P37-worker-never-detected | GuardHookCallerTests.WorkerLane_TopLevelOnlyDydoCommand_IsRefused | `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 501 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P38-only-first-dydo-token | GuardHookCallerTests.WorkerLane_EveryDydoTokenInTheLine_IsChecked | `Commands/GuardCommand.cs` | Failed!  - Failed:     4, Passed:     2, Skipped:     0, Total:     6, Duration: 614 ms | Assert.Equal() Failure: Strings differ |
| P39-daily-validation-off | GuardHookCallerTests.DailyValidation_ReportsAMissingClaudeGuard_AndAllowsTheCall | `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 143 ms | Assert.StartsWith() Failure: String start does not match |
| P40-validation-unthrottled | GuardHookCallerTests.DailyValidation_RunsOncePerDay | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 144 ms | Assert.Equal() Failure: Strings differ |
| P41-DYD39-state-where-it-runs | GuardHookCallerTests.DailyValidation_LeavesNoDydoStateOutsideTheDydoRoot | `Commands/GuardCommand.cs`; `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 436 ms | a dydo folder appeared where the guard ran |
| P42-DYD881-original-bug | GuardHookCallerTests.HereStringBacktick_IsRefused_NotFailedOpen | `Services/ShellReader.cs` | Failed!  - Failed:     2, Passed:     0, Skipped:     0, Total:     2, Duration: 91 ms | Assert.DoesNotContain() Failure: Sub-string found |
| P43-over-eager-backtick-fix | GuardHookCallerTests.HereStringClosedBacktick_IsAllowed | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 74 ms | Expected an allowed call but got exit 0. |
| P44-allow-writes-stdout | GuardHookProcessTests.AllowedCall_ExitsZeroWithEmptyStdout | `Commands/GuardCommand.Refusal.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 176 ms | exit 0 |
| P45-DYD675-response-files | GuardHookProcessTests.HereStringArgument_IsTextAndGetsAVerdict | `Commands/CliParsing.cs` | Failed!  - Failed:     1, Passed:     0, Skipped:     0, Total:     1, Duration: 124 ms | Assert.DoesNotContain() Failure: Sub-string found |
| P46-new-file-nudge-before-tiers | GuardHookWriteTargetTests.NewFileNudge_RunsAfterTheTiers | `Commands/GuardCommand.cs`; `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:     0, Skipped:     0, Total:     3, Duration: 92 ms | BLOCKED: Any new file. |
| P47-B1-crlf-lines-skipped | GuardHookWriteTargetTests.PatchTarget_IsJudgedByItsKind, GuardHookPathTierTests.HostMemoryWrite_IsRefusedOnlyInAMemoryFolder | `Models/HookInputExtensions.cs` | Failed!  - Failed:     5, Passed:    13, Skipped:     0, Total:    18, Duration: 751 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P48-B1-header-trims-spaces-only | GuardHookWriteTargetTests.PatchTarget_IsJudgedByItsKind, GuardHookPathTierTests.HostMemoryWrite_IsRefusedOnlyInAMemoryFolder | `Models/HookInputExtensions.cs` | Failed!  - Failed:     3, Passed:    15, Skipped:     0, Total:    18, Duration: 677 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P49-B2-only-the-default-claude-profile | GuardHookPathTierTests.HostMemoryWrite_IsRefusedOnlyInAMemoryFolder | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     8, Skipped:     0, Total:     9, Duration: 749 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P50-B2-auto-memory-directory-ignored | GuardHookPathTierTests.HostMemoryWrite_IsRefusedOnlyInAMemoryFolder | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     8, Skipped:     0, Total:     9, Duration: 525 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P51-B2-folder-prefix-without-separator | GuardHookPathTierTests.HostMemoryWrite_IsRefusedOnlyInAMemoryFolder | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     8, Skipped:     0, Total:     9, Duration: 426 ms | Expected an allowed call but got exit 0. |
| P52-B3-host-memory-judges-unresolved-targets | GuardHookPathTierTests.HostMemoryWrite_IsRefusedOnlyInAMemoryFolder | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     8, Skipped:     0, Total:     9, Duration: 550 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P53-B4-new-file-warns-before-blocks | GuardHookNudgeTests.HardBlock_NeitherArmsNorSpendsTheWarnOnTheSameCall | `Commands/GuardCommand.NewFileNudges.cs` | Failed!  - Failed:     2, Passed:     4, Skipped:     0, Total:     6, Duration: 1 s | try 2: BLOCKED: Warning A |
| P54-B4-path-tier-after-warns | GuardHookNudgeTests.HardBlock_NeitherArmsNorSpendsTheWarnOnTheSameCall | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     4, Skipped:     0, Total:     6, Duration: 1 s | try 1: BLOCKED: Warning A |
| P55-B5-new-file-entry-counts-as-the-shipped-block | GuardHookNudgeTests.IndirectDydo_IsBlockedOnEveryTry | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     3, Skipped:     0, Total:     4, Duration: 640 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P56-B6-patch-targets-sorted-by-path | GuardHookWriteTargetTests.NewFileNudge_FiresOnlyOnAFileAWriteToolCreates | `Models/HookInputExtensions.cs` | Failed!  - Failed:     1, Passed:    11, Skipped:     0, Total:    12, Duration: 625 ms | Assert.Equal() Failure: Strings differ |
| P57-B7-file-path-traversal-unresolved | GuardHookPathTierTests.DydoSystemState_IsOffLimitsWithAnEmptyOffLimitsFile | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     3, Skipped:     0, Total:     4, Duration: 126 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P58-B8-notebook-path-ignored | GuardHookPathTierTests.ProtectedFile_FileToolWrite_IsRefused | `Models/HookInputExtensions.cs` | Failed!  - Failed:     1, Passed:     3, Skipped:     0, Total:     4, Duration: 290 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P59-B9-cd-chain-never-refused | GuardHookPathTierTests.CdChainedWithACommand_IsRefused | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:     2, Skipped:     0, Total:     4, Duration: 669 ms | Assert.Equal() Failure: Strings differ |
| P60-B10-dotnet-run-pattern-matches-at-end | GuardHookNudgeTests.DotnetRun_IsBlockedOnlyWhenItRunsDydo | `Services/ConfigFactory.cs` | Failed!  - Failed:     2, Passed:     3, Skipped:     0, Total:     5, Duration: 702 ms | Assert.Equal() Failure: Strings differ |
| P61-B11-mode-set-clears-other-warns | GuardHookNudgeTests.ModeSet_IsWarnedOncePerCommand | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:     1, Skipped:     0, Total:     2, Duration: 648 ms | BLOCKED: dydo mode set changes the mode of every agent on this machine. Run this only if you are the chief of staff readying overnight mode or ending it; otherw |
| P62-B12-non-object-settings-pass | GuardHookCallerTests.DailyValidation_ReportsAMissingClaudeGuard_AndAllowsTheCall | `Services/ClaudeGuardWiring.cs` | Failed!  - Failed:     1, Passed:     3, Skipped:     0, Total:     4, Duration: 293 ms | Assert.StartsWith() Failure: String start does not match |
| P63-S1-no-cwd-resolves-against-project-root | GuardHookWriteTargetTests.NewFileNudge_FiresOnlyOnAFileAWriteToolCreates | `Commands/GuardCommand.NewFileNudges.cs` | Failed!  - Failed:     2, Passed:    10, Skipped:     0, Total:    12, Duration: 519 ms | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P64-S2-github-not-exempt | GuardHookWriteTargetTests.NewMarkdownOutsideDydo_PassesWithANotice | `Services/ConfigFactory.cs` | Failed!  - Failed:     1, Passed:     5, Skipped:     0, Total:     6, Duration: 192 ms | Assert.Equal() Failure: Values differ |
| P65-B2-named-profile-agent-memory-unmatched | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:   193, Skipped:     0, Total:   195, Duration: 6 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P66-B2-projects-memory-broadened-to-all-project-contents | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 5 s | Expected an allowed call but got exit 0. |
| P67-B2-claude-config-dir-ignored | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:   193, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P68-B2-user-settings-auto-memory-unread | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P69-B2-local-settings-auto-memory-unread | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P70-B2-codex-home-default-dropped | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P71-B2-codex-memories-broadened-to-codex-home | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:   193, Skipped:     0, Total:   195, Duration: 5 s | Expected an allowed call but got exit 0. |
| P72-B2-agent-memory-broadened-to-whole-profile | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 5 s | Expected an allowed call but got exit 0. |
| P73-B2-project-agent-memory-unmatched | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:   192, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P74-B3-worker-host-memory-gets-no-write-targets | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P75-B3-worker-host-memory-unchecked | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:   193, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P76-B3-worker-gets-unresolved-patch-targets | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:   193, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P77-B3-worker-traversal-unresolved | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P78-B3-worker-host-memory-reads-meet-off-limits | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 6 s | Expected an allowed call but got exit 0. |
| P79-B3-worker-off-limits-unchecked | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:   192, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P80-B3-worker-search-path-unchecked | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P81-B3-worker-protected-unchecked | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   193, Skipped:     0, Total:   194, Duration: 6 s | BLOCKED: Any new file. |
| P82-B3-worker-shell-ops-unchecked | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P83-B3-worker-patch-tiers-unchecked | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     5, Passed:   190, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P84-B3-worker-new-file-nudges-unchecked | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     2, Passed:   193, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P85-B6-patch-targets-grouped-by-kind | the area | `Models/HookInputExtensions.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 6 s | Assert.Equal() Failure: Strings differ |
| P86-B6-patch-targets-grouped-by-kind-descending | the area | `Models/HookInputExtensions.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 5 s | Assert.Equal() Failure: Strings differ |
| P87-B6-last-target-fills-the-capture | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:   192, Skipped:     0, Total:   195, Duration: 5 s | Assert.Equal() Failure: Strings differ |
| P88-B6-update-may-create | the area | `Models/HookInputExtensions.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 5 s | Expected an allowed call but got exit 0. |
| P89-B6-delete-may-create | the area | `Models/HookInputExtensions.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 5 s | Expected an allowed call but got exit 0. |
| P90-B6-host-memory-skips-add | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 6 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P91-B6-host-memory-skips-delete | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P92-B6-host-memory-skips-move-to | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 6 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P93-B12-only-json-exception-caught | the area | `Services/ClaudeGuardWiring.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 6 s | Assert.StartsWith() Failure: String start does not match |
| P94-B12-only-invalid-operation-caught | the area | `Services/ClaudeGuardWiring.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 6 s | Assert.StartsWith() Failure: String start does not match |
| P95-B12-io-exception-uncaught | the area | `Services/ClaudeGuardWiring.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 9 s | Assert.StartsWith() Failure: String start does not match |
| P96-B12-unauthorized-access-uncaught | the area | `Services/ClaudeGuardWiring.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 5 s | Assert.StartsWith() Failure: String start does not match |
| P97-B12-memory-settings-read-catches-json-only | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:   192, Skipped:     0, Total:   195, Duration: 9 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P98-B12-memory-settings-read-catches-invalid-operation-only | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     3, Passed:   192, Skipped:     0, Total:   195, Duration: 7 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P99-B12-memory-settings-read-io-uncaught | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 6 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P100-B12-memory-settings-read-unauthorized-uncaught | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   194, Skipped:     0, Total:   195, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P101-DYD1772-project-settings-auto-memory-unread | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   192, Skipped:     0, Total:   193, Duration: 6 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P102-DYD1770-validation-io-uncaught | the area | `Services/ClaudeGuardWiring.cs` | Failed!  - Failed:     1, Passed:   192, Skipped:     0, Total:   193, Duration: 5 s | Assert.StartsWith() Failure: String start does not match |
| P103-DYD1770-memory-settings-read-io-uncaught | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   192, Skipped:     0, Total:   193, Duration: 5 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P104-DYD1770-validation-io-uncaught-no-file-locking | the area | `Services/ClaudeGuardWiring.cs` | Failed!  - Failed:     1, Passed:   192, Skipped:     0, Total:   193, Duration: 6 s | Assert.StartsWith() Failure: String start does not match |
| P105-DYD1770-memory-settings-read-io-uncaught-no-file-locking | the area | `Commands/GuardCommand.cs` | Failed!  - Failed:     1, Passed:   192, Skipped:     0, Total:   193, Duration: 6 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P106-DYD1775-fixture-root-ignores-ancestor-config | the area, under Ra | `GuardHook/FixtureRoot.cs` | Failed!  - Failed:   193, Passed:     0, Skipped:     0, Total:   193, Duration: 150 ms | A dydo.json above the case's project would decide it: /var/tmp/dyd1734-r4-hostile/a/tmp/dydo.json |
| P107-DYD1775-setup-skips-ancestor-check | the area, under Ra | `GuardHook/FixtureRoot.cs`, `GuardHook/GuardHookCaseBase.cs` | Failed!  - Failed:   191, Passed:     2, Skipped:     0, Total:   193, Duration: 558 ms | Expected success but got exit code 2. |
| P108-DYD1776-inline-body-rows-without-checkout | the area, under Rb | `GuardHook/GuardHookNudgeTests.cs` | Failed!  - Failed:     2, Passed:   191, Skipped:     0, Total:   193, Duration: 7 s | Assert.StartsWith() Failure: String start does not match |
| P109-DYD1777-settings-interpolated | the area, under Rc | `GuardHook/GuardHookPathTierTests.cs` | Failed!  - Failed:     3, Passed:   190, Skipped:     0, Total:   193, Duration: 6 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P110-DYD1779-lexical-ancestry-only | the area | `GuardHook/FixtureRoot.cs` | Failed!  - Failed:     1, Passed:   204, Skipped:     0, Total:   205, Duration: 11 s | Assert.Throws() Failure: No exception was thrown |
| P110b-DYD1779-lexical-ancestry-only-under-H1 | the area, under H1 | `GuardHook/FixtureRoot.cs` | Failed!  - Failed:   199, Passed:     6, Skipped:     0, Total:   205, Duration: 106 ms | A dydo.json above the case's project would decide it: /var/tmp/dyd1734-r5-hostile/h1/foreign-project/dydo.json |
| P111-DYD1779-fallback-restored | the area | `GuardHook/FixtureRoot.cs` | Failed!  - Failed:     4, Passed:   201, Skipped:     0, Total:   205, Duration: 10 s | Assert.Throws() Failure: No exception was thrown |
| P111b-DYD1779-fallback-restored-under-H2 | the area, under H2 | `GuardHook/FixtureRoot.cs` | Failed!  - Failed:   205, Passed:     0, Skipped:     0, Total:   205, Duration: 110 ms | System.UnauthorizedAccessException : Access to the path '/var/tmp/dyd1734-r5-hostile/h2/grandparent/dydo-integration-test-935edb87' is denied. |
| P112-DYD1779-no-restore-on-throw | the area | `GuardHook/FixtureRoot.cs` | Failed!  - Failed:     1, Passed:   204, Skipped:     0, Total:   205, Duration: 10 s | Assert.Equal() Failure: Collections differ |
| P113-DYD1779-no-restore-in-constructor-body | the area | `GuardHook/GuardHookCaseBase.cs` | Failed!  - Failed:     1, Passed:   204, Skipped:     0, Total:   205, Duration: 10 s | Assert.Equal() Failure: Strings differ |
| P114-DYD1779-allocation-on-lexical-path | the area | `GuardHook/FixtureRoot.cs` | Failed!  - Failed:     4, Passed:   201, Skipped:     0, Total:   205, Duration: 12 s | a linked last folder |
| P115-DYD1779-link-followed-in-last-folder-only | the area | `GuardHook/FixtureRoot.cs` | Failed!  - Failed:     1, Passed:   204, Skipped:     0, Total:   205, Duration: 11 s | a linked middle folder |
| P116-DYD1780-backslash-rewritten | the area | `GuardHook/HostIsolation.cs` | Failed!  - Failed:     1, Passed:   204, Skipped:     0, Total:   205, Duration: 12 s | Assert.StartsWith() Failure: String start does not match |
| P116b-DYD1780-backslash-rewritten-under-H3 | the area, under H3 | `GuardHook/HostIsolation.cs` | Failed!  - Failed:    22, Passed:   183, Skipped:     0, Total:   205, Duration: 11 s | System.Text.Json.JsonReaderException : The input does not contain any JSON tokens. Expected the input to start with a valid JSON token, when isFinalBlock is tru |
| P117-DYD1783-root-check-removed | the area | `GuardHook/FixtureRoot.cs` | Failed!  - Failed:     3, Passed:   203, Skipped:     0, Total:   206, Duration: 9 s | Assert.Throws() Failure: No exception was thrown |
| P117b-DYD1783-root-check-removed-under-H4 | the area, under H4 | `GuardHook/FixtureRoot.cs` | Failed!  - Failed:   206, Passed:     0, Skipped:     0, Total:   206, Duration: 148 ms | System.UnauthorizedAccessException : Access to the path '/dydo-host-ef6b14f8' is denied. |
| P118-DYD1782-case-root-bypassed | the area | `GuardHook/GuardHookCaseBase.cs` | Failed!  - Failed:     1, Passed:   205, Skipped:     0, Total:   206, Duration: 8 s | Assert.Equal() Failure: Strings differ |
| P119-DYD1782-host-root-bypassed | the area | `GuardHook/GuardHookCaseBase.cs` | Failed!  - Failed:     1, Passed:   205, Skipped:     0, Total:   206, Duration: 9 s | Assert.Equal() Failure: Strings differ |
| P120-DYD1782-temp-folder-redirected | the area | `GuardHook/GuardHookCaseBase.cs` | Failed!  - Failed:     1, Passed:   205, Skipped:     0, Total:   206, Duration: 9 s | Assert.Equal() Failure: Strings differ |
| P114r-DYD1779-allocation-on-lexical-path | the area | `GuardHook/FixtureRoot.cs` | Failed!  - Failed:     7, Passed:   199, Skipped:     0, Total:   206, Duration: 9 s | a linked last folder |
| P115r-DYD1779-link-followed-in-last-folder-only | the area | `GuardHook/FixtureRoot.cs` | Failed!  - Failed:     1, Passed:   205, Skipped:     0, Total:   206, Duration: 10 s | a linked middle folder |
| P116r-DYD1780-backslash-rewritten | the area | `GuardHook/HostIsolation.cs` | Failed!  - Failed:     1, Passed:   205, Skipped:     0, Total:   206, Duration: 10 s | Assert.StartsWith() Failure: String start does not match |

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
both. The third, `SHELL`, is in the checklist below.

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
`cbca18765`, in one capped, gate-locked run. A plant marked `b` ran under H4, below; the others ran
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

### The hermeticity checklist

Every environment input that the guard, `dydo init` or the daily validation reads, and how the
fixture controls it. The factory copies this list for the next areas: an area's fixtures control
each input its code reads, or the record says why not.

| Input | Read by | Fixture control | Proved by |
|---|---|---|---|
| A `dydo.json` at or above the project | init (refuses), the guard's config, the daily validation (its root) | `FixtureRoot` refuses a temp folder with one at or above it, on its own path or its real path, and names the file; nothing is allocated elsewhere. Setup asserts none is above the project and that init succeeded | H1, H2, Ra, Rf, P110, P110b, P111, P111b |
| A `.git` at or above the project | git, in the PR-ready check and the body-file read | Every PR-body row runs in its own pushed checkout; the spawned DYD-675 push is refused by the dangerous-pattern check before any git lookup | Rb, Rf, P108 |
| `TMPDIR` (`TMP` on Windows) | the fixtures' own allocation; not the guard | Read once, by `FixtureRoot`, which allocates under its real path. Every case gets that root through its constructor (`IntegrationTestBase(parent)`, `HostIsolation(parent)`); no fixture sets the variable. Every fixture file is serialized; a backslash is kept off Windows | H1, H3, Rc, P109, P114-P116b, P114r-P116r, P118-P120 |
| A temp folder that resolves to the filesystem root | where every fixture would be allocated | `FixtureRoot` refuses a real path with no parent (`/`, a drive, a UNC share) and names it, before anything is set or allocated | H4, P117, P117b |
| `HOME` (the user's home off Windows) | the guard's `~/.claude*` and `~/.codex` folders; git's `~/.gitconfig` | Scratch `HOME` (`HostIsolation`) | Rd, Rf, r3's H2 |
| `CLAUDE_CONFIG_DIR` | the guard: user settings and their `autoMemoryDirectory`, memory roots | Scratch folder | Rd, Rf |
| `CODEX_HOME` | the guard: Codex memories | Scratch folder; one row unsets it | Rd, Rf |
| `XDG_CONFIG_HOME` | git's config | Cleared | Rd, Rf |
| `GH_REPO` | the guard: the repository a PR call names | Cleared | Rd, Rf |
| Every `GIT_*` (`GIT_DIR`, `GIT_WORK_TREE`, `GIT_CONFIG_*`) | git | Cleared; the PR-ready check's isolated call also strips them | Rd, Rf |
| `DOTNET_SYSTEM_IO_DISABLEFILELOCKING` | .NET file locks | `MakeUnopenable` holds no POSIX lock | Re, P104, P105 |
| The user (root) | file permissions | `MakeUnopenable` is a self-link off Windows, which root cannot open either | r3's P102, P103 |
| The working directory | every walk-up | `IntegrationTestBase` sets it to the project; a row that moves it stays inside the project | every row |
| stdin and arguments | the hook payload | The case builds them, serialized | every row |
| `DYDO_*` (`DYDO_WINDOW`) | not read by the guard, init or validate | `IntegrationTestBase` clears `DYDO_WINDOW` and restores it on dispose; the runner strips `DYDO_*`. A constructor that throws after clearing it, as under `umask 0111`, leaves it cleared (DYD-1784) | none needed |
| `SHELL` | the dialect of a Codex shell call off Windows | Not controlled: no area row sends a Codex shell call. The runner sets `SHELL=dydo-test-no-shell` | none needed |
| The Windows profile | `UserProfile` on Windows is the known folder, not `HOME` | Not controlled on Windows. The rows build `{H}` from the same call the guard makes, and `CLAUDE_CONFIG_DIR` and `CODEX_HOME` are scratch, so no real profile file is read | the `guard-windows` job |
| The system git config | git | Not controlled: it is machine-wide and root-owned, so no driver can plant it. `PushedRepository` sets the identity and signing it needs in the checkout | none |
| `PATH` | which `git` and `dotnet` run | The runner's | none |
| The clock | the daily validation's 24-hour throttle | A fresh project has no stamp; a case's two calls are seconds apart | every daily-validation row |

The driver (kept out of the repo) builds each hostile folder fresh under
`/var/tmp/dyd1734-r4-hostile/<env>`, lists it, runs the whole area under the gate lock and the 8G
cap, lists it again and diffs the two listings. The hostile values reach the test host, and the
processes it spawns, through a `.runsettings` file's `EnvironmentVariables`. The runner and its
build get a clean `TMPDIR` of their own, so the build is not under test and writes nothing into
the hostile folders. Two runner limits made that necessary, and neither is a fixture's:
- A whole-runner `TMPDIR` holding a `"` stops the build before any test runs: csc fails with
  `CS2011: Error opening response file '…/c/weird'`.
- SDK 11's `dotnet test -e NAME=VALUE` reaches the build too, with the same error.

Each run's command is the area gate with `--settings <the run's .runsettings>` appended:
`/var/tmp/dydo-gate-lock.sh systemd-run --user --scope --slice=app-t3code-agents.slice -p
MemoryMax=8G -p MemorySwapMax=0 -p OOMPolicy=continue timeout 3600 python3.14
DynaDocs.Tests/coverage/gap_check.py test --stack dotnet -- --filter
"FullyQualifiedName~DynaDocs.Tests.Integration.GuardHook|FullyQualifiedName~GuardHookProcessTests"
--settings /tmp/dyd1734-r4/<run>.runsettings`. They ran on the fix's working tree over `e6f88b625`.
The result paths are under `DynaDocs.Tests/coverage/results/` in the writer's checkout.

| Run | The test host's environment | Area | Exit | Hostile folders after the run | Result |
|---|---|---|---|---|---|
| Ra | `TMPDIR` holds `{"structure":{"root":"foreign-dydo"}}` as `dydo.json` | 193 passed, 0 skipped | 0 | unchanged; no `foreign-dydo` | `run-1796271263177-c4be70f8` |
| Rb | `TMPDIR` is a git checkout, after `git init` and one commit | 193 passed, 0 skipped | 0 | unchanged | `run-1796271286826-6f33b68b` |
| Rc | `TMPDIR` is `…/c/we"ird dir é` | 193 passed, 0 skipped | 0 | unchanged | `run-1796271309768-a48d95a1` |
| Rd | `HOME`, `CLAUDE_CONFIG_DIR` and `CODEX_HOME` hostile, their settings naming the temp root as `autoMemoryDirectory`; `XDG_CONFIG_HOME` hostile; `GH_REPO=hostile-owner/elsewhere`; `GIT_DIR` and `GIT_WORK_TREE` naming a foreign checkout; a hostile `~/.gitconfig` (`init.defaultBranch=hostile-trunk`, `commit.gpgsign=true`, a `core.hooksPath` whose hooks fail and leave a marker) | 193 passed, 0 skipped | 0 | one file added, `xdg/Reqnroll/userid`; no hook marker | `run-1796271328870-002dba99` |
| Re | `DOTNET_SYSTEM_IO_DISABLEFILELOCKING=1` | 193 passed, 0 skipped | 0 | unchanged | `run-1796271352568-62312358` |
| Rf | Ra, Rb and Rd together: `TMPDIR` holds the foreign `dydo.json` and is a git checkout; the settings name the fixture root | 193 passed, 0 skipped | 0 | one file added, `xdg/Reqnroll/userid`; no hook marker | `run-1796271382317-ba3d8e36` |

The `userid` file is Reqnroll's telemetry id (`UserUniqueIdStore` in `Reqnroll.dll`). Reqnroll
writes it to the ApplicationData folder, which is `XDG_CONFIG_HOME` on Linux, when the test
assembly loads, before any case runs. It is the test framework's write, not a fixture's or the
guard's. An earlier pass set the hostile `TMPDIR` on the whole runner instead, as r4's reviewer
did. Ra and Rb passed that way too, 193 of 193, and the only writes in the hostile folders were the
build's `NuGetScratch` and temp files.

The r5 fix reran Ra to Rf and added H1 to H3, with the same driver method under
`/var/tmp/dyd1734-r5-hostile/<env>` and `/tmp/dyd1734-r5/<run>.runsettings`, on the fix's working
tree over `e54bd2af9`. The area is now 205 rows. "Fails loudly" means every row fails at setup with
`System.InvalidOperationException : a dydo.json at <path> sits above the temp folder; run the tests
with a TMPDIR outside any dydo project`, before anything is set or allocated.

| Run | The test host's environment | Area | Exit | Hostile folders after the run | Result |
|---|---|---|---|---|---|
| H1 | `TMPDIR` is a link to `foreign-project/tmp`, and `foreign-project` holds `{"structure":{"root":"foreign-dydo"}}` as `dydo.json` | 205 fail loudly, naming `…/h1/foreign-project/dydo.json` | 1 | unchanged; no `foreign-dydo` | `run-1796273253373-099c7da8` |
| H2 | `TMPDIR` is `grandparent/parent/tmp`; `parent` holds the foreign `dydo.json`; `grandparent` is mode 0555 | 205 fail loudly, naming `…/h2/grandparent/parent/dydo.json`; no `UnauthorizedAccessException` | 1 | unchanged | `run-1796273263514-fc769f7a` |
| H3 | `TMPDIR` is `…/h3/we"ird dir é back\slash`, a literal backslash | 183 passed, 22 failed, 0 skipped | 1 | unchanged; no `dydo-host-*` left | `run-1796273272830-fdb75ed3` |
| Ra | as in r4 | 205 fail loudly, naming `…/a/tmp/dydo.json` | 1 | unchanged | `run-1796273290206-fde3a7d5` |
| Rb | as in r4 | 205 passed, 0 skipped | 0 | unchanged | `run-1796273304750-457c9a80` |
| Rc | as in r4 | 205 passed, 0 skipped | 0 | unchanged | `run-1796273329868-607326be` |
| Rd | as in r4 | 205 passed, 0 skipped | 0 | one file added, `xdg/Reqnroll/userid`; no hook marker | `run-1796273356100-64e4319d` |
| Re | as in r4 | 205 passed, 0 skipped | 0 | unchanged | `run-1796273385818-ccd791e7` |
| Rf | as in r4 | 205 fail loudly, naming `…/f/tmp/dydo.json` | 1 | one file added, `xdg/Reqnroll/userid`; no hook marker | `run-1796273414619-16a81ad0` |

- **Ra and Rf now fail loudly, by design.** In r4 the fallback moved the fixtures above the foreign
  `dydo.json`, so both passed. Under the r5 rule a temp folder below a `dydo.json` is the runner's
  to fix, and setup refuses it.
- **`TMPDIR` in H1 and H2.** The temp folder resolves before the variable is set, so a refused
  temp folder never changes it. `FailedSetup_LeavesTheProcessAsItWas` proves the restore for a
  setup that throws after the variable is set (P112).
- **H3 is the product's, not a fixture's.** The 22 red rows are guard rows that should refuse and
  pass instead: the protected-file, new-file-nudge and host-memory rows. dydo reads `\` as a path
  separator on every platform (`Utils/PathUtils.cs`, `Commands/GuardCommand.cs:431`), so a project
  whose real path holds a literal backslash is judged against a path that does not exist. The same
  run on `e54bd2af9` failed 21 of 193 rows, the same 21, and leaked 193 `dydo-host-*` folders
  (`run-1796273823892-3a4ecc7b`, in a scratch checkout of that commit). The one new red row is
  `{U}/MEMORY.md`. The old rewrite had moved the homes into the sibling tree that the guard's
  rewritten path names, which hid it. No fixture can avoid this while every fixture stays inside
  the temp folder. Passing H3 needs a product change, which is outside this ticket.

The r6 fix added H4 and reran H1, H2 and Rb to Re, with the same method under
`/var/tmp/dyd1734-r6-hostile/<env>` and `/var/tmp/dyd1734-r6/<run>.runsettings`, on the fix's
working tree over `cbca18765`. The area is now 206 rows. Each run also listed the top-level entries
of `/` that match `dydo-*`, before and after the run.

| Run | The test host's environment | Area | Exit | Hostile folders after the run | `/dydo-*` before / after | Result |
|---|---|---|---|---|---|---|
| H4 | `TMPDIR` is a link to `/` | 206 fail at setup with `the temp folder resolves to the filesystem root /; run the tests with a TMPDIR that is a real folder` | 1 | unchanged | none / none | `run-1796275493555-22ef4e6c` |
| H1 | as in r5 | 206 fail loudly, naming `…/h1/foreign-project/dydo.json` | 1 | unchanged; no `foreign-dydo` | none / none | `run-1796275509047-06f47627` |
| H2 | as in r5 | 206 fail loudly, naming `…/h2/grandparent/parent/dydo.json`; no `UnauthorizedAccessException` | 1 | unchanged | none / none | `run-1796275522951-c0dcafe8` |
| Rb | as in r4 | 206 passed, 0 skipped | 0 | unchanged | none / none | `run-1796275536414-abd76800` |
| Rc | as in r4 | 206 passed, 0 skipped | 0 | unchanged | none / none | `run-1796275560598-92d52c45` |
| Rd | as in r4 | 206 passed, 0 skipped | 0 | one file added, `xdg/Reqnroll/userid`; no hook marker | none / none | `run-1796275579090-9f661a95` |
| Re | as in r4 | 206 passed, 0 skipped | 0 | unchanged | none / none | `run-1796275599780-c1e552f6` |

- **No variable is ever set in H1, H2 or H4.** A refused temp folder throws in the case's
  constructor argument, before any base constructor runs.
- **H4 is a non-root run.** `/` was not writable, so an unchanged root listing alone proves
  nothing. P117b shows what the check prevents.
