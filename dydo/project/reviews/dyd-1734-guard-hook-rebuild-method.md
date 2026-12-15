---
area: project
type: reference
---

# DYD-1734 - Method steps 1 to 12, cuts and counts

The [guard-hook review](./dyd-1734-guard-hook-rebuild.md) includes the
[red-check record](./dyd-1734-guard-hook-rebuild.md#red-check-record) for step 6.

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
   tag names. See the red-check record. Two lessons: `TreatWarningsAsErrors` with IDE0051/IDE0060 turns a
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
      environment and diffs a listing of the hostile folders. See the hermeticity checklist.

[Continue with steps 13 and 14](./dyd-1734-guard-hook-rebuild.md#steps-13-and-14) · [Hermeticity checklist](./dyd-1734-guard-hook-rebuild.md#the-hermeticity-checklist)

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
so the full suite ran too. See the r6 gates in "Red checks by round" for the result.

[Red-check record](./dyd-1734-guard-hook-rebuild.md#red-check-record) · [Round results](./dyd-1734-guard-hook-rebuild-rounds.md)
