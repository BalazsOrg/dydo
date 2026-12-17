---
area: project
type: reference
---

# DYD-3321 - The guard command-line tests, rebuilt from the spec

[DYD-3321](https://linear.app/bodnar-balazs/issue/DYD-3321), one area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), on base
`51d4bdaa8fedb600ef31a653e2fe734e53767e30`. It copies the method of
[the guard-hook rebuild](./dyd-1734-guard-hook-rebuild.md). This record is the author's; it claims
no independent review. The plant table is in
[the red-check record](./dyd-1741-guard-cli-rebuild-plants.md).

## The area

The guard's entry points outside the PreToolUse hook:

- the diagnostic argument mode, `dydo guard --action/--path/--command`;
- the `dydo guard lift` command;
- the post-write hook as a host spawns it.

The PreToolUse rows of a lift (each write route under a lift, the agent refusal, the record's
reach) stay in `Integration/GuardHook/`, the guard-hook area. The in-process post-write lane
(`GuardHookSkillCommentTests`) stays there too.

## Wipe

`97da5c39b` deleted `Integration/GuardLiftCommandTests.cs`, `Services/GuardLiftTests.cs` and
`EndToEnd/GuardPostWriteProcessTests.cs`. The trap pass read them at `51d4bdaa8`, and the
carried-in rows (`GuardAtCommandTests`, `GuardAtCommandProcessTests`, the argument-mode rows of
`GuardIntegrationTests`) at `b8b423ae7`. Live references: none; only historical changelog
entries name the old files.

## Behaviour list

From `dydo/reference/dydo-commands-core.md` (`dydo guard`, `dydo guard lift`),
`dydo/understand/guard-system-hook.md` (After a Write Lands), `dydo/understand/guard-system-paths.md`
(the protected tier) and `dydo/understand/guard-system-denylist.md` (the force-push row). Each
behaviour's case is named by method. Expected values come from the spec's words: exit 0 and exit
2, `BLOCKED:`, `off-limits`, `protected`, `dydo merge`, `every worktree`, `third-party-notices/`,
`WARNING:` and `deadline`. The record's fields are read by meaning: the lift time and expiry as
UTC instants, the path and the working directory, in any order. The report is read for the expiry's
clock time in the user's zone and in UTC, not for its format. Two phrases are the command's own and
no spec source's. The outside-git scope, `this checkout only`, answers the spec's "whether the lift
covers every worktree". The 4 s and 5 s bounds are asserted with the tolerance their comments state.

| Behaviour the spec promises | Case |
|---|---|
| Diagnostic mode: exit 0 allows | `GuardArgumentModeTests.OrdinaryPath_IsAllowed` |
| Diagnostic mode: exit 2 blocks with `BLOCKED:` on stderr; off-limits blocks every operation, reads included | `OffLimitsPath_IsRefusedForEveryOperation` |
| Protected paths: readable by any tool, writable by none | `ProtectedPath_IsReadableAndNeverWritable` |
| A `--command` that no rule refuses exits 0 | `HarmlessCommandText_IsAllowed` |
| `--command` is judged by the path tiers, the dangerous-command rules, the merge routes and the shipped nudges | `CommandText_MeetsTheShellRules` |
| The project's own nudges bind | `ConfiguredBlockNudge_RefusesItsCommand` |
| An argument starting with `@` is text and gets a verdict | `TextStartingWithAt_GetsAVerdict`, `AtNamingAnExistingFile_IsNeverRead` |
| `<minutes>` is a positive whole number; anything else exits non-zero | `GuardLiftCommandTests.Minutes_NotAPositiveWholeNumber_IsRefused` |
| A path relative to the project root or absolute opens that one file | `PathLift_OpensThatOneFile` |
| Without a path, the whole protected tier opens; off-limits stays closed | `WholeLift_OpensTheProtectedTier_NotOffLimits` |
| Naming an off-limits path, `dydo/_system` or the record exits 2 | `OffLimitsPath_IsRefused` |
| No lift opens a path that, named from the root of the checkout holding it, is off-limits to the project asking, under that checkout's `files-off-limits.md`, or in its `dydo/_system`; a sibling's protected file none of these holds opens | `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed` |
| One JSON line appended per lift: path or `"whole": true`, lift time and expiry in UTC, working directory | `EachLift_AppendsOneRecordLine` |
| It prints the paths opened, the expiry in local time and UTC, and that it covers every worktree | `Report_NamesWhatOpensUntilWhenAndItsScope` |
| A path may lie outside the tier; one outside the repository is named absolutely | `PathOutsideTheTier_IsRecorded` |
| The record sits in the git common dir and names the path from its checkout's root, so one lift covers every worktree | `LiftInALinkedWorktree_OpensTheFileInTheMainCheckout` |
| Outside git: the record sits in `dydo/_system/.local/guard-lift/` under the project root whatever `structure.root` names; the command says the lift covers this checkout only | `OutsideGit_RecordsUnderTheProjectsSystemFolder` |
| The post-write hook starts outside the full command tree, so it runs from a deleted working directory, on Claude's and Codex's argv | `GuardPostWriteProcessTests.FromADeletedWorkingDirectory_ExitsZeroAndStillNudges` |
| It waits up to 4 s for its payload, on Claude's and Codex's argv: a payload at 3.5 s is read | `APayloadThatArrivesLate_IsStillRead` |
| A file with no length (a FIFO) is not read | `AFifoUnderSkills_IsNotRead` |
| The whole check runs under a 5 s deadline, abandoned with a warning, and still shows each comment whose marker it claimed: the process lives at least 5 s and under 8.5 s | `ACheckPastItsDeadline_ShowsWhatItFound` |
| `--post-write` chooses the lane before the payload is read: no payload leads it into a refusal | `ThePostWriteHook_NeverRefuses` |

Covered elsewhere, so not repeated here:

- A path lift compares by filesystem identity (`DYDO.JSON` is not `dydo.json` on Linux):
  `GuardHookLiftTests.PathLift_ComparesByFilesystemIdentity`.
- A lift expires on its own: `GuardHookLiftTests.Lift_ExpiresOnItsOwn`.
- Every write route opens under a lift: `GuardHookLiftTests.PathLift_OpensEveryWriteRouteToThatPath`.
- The guard refuses `dydo guard lift` in any agent tool call: `GuardHookLiftTests.AgentRunningGuardLift_IsRefused`.
- `--host claude` still reads its payload from stdin: `GuardHookProcessTests.AllowedCall_ExitsZeroWithEmptyStdout`
  spawns `guard --host claude` with its payload on stdin. The guard-hook area's daily-validation
  rows send it in process (DYD-1734 method step 2).
- A comment is shown once, with its own marker: `GuardHookSkillCommentTests`.

The argument mode's diagnostic default (`--path` without `--action` reads as `edit`) is in no spec
source, so no case asserts it.

## Traps

Ported as boundary cases, each carrying the bug's input:

| Trap | Old row | New case |
|---|---|---|
| DYD-675, `@` text read as a response file or spliced into the arguments | `GuardAtCommandTests` CLI rows; `GuardAtCommandProcessTests` `--path`, `--action` and existing-file rows | `TextStartingWithAt_GetsAVerdict`, `AtNamingAnExistingFile_IsNeverRead` (in-process; `RunAsync` parses through `CliParsing`, as Program.cs does) |
| issue 0302, a `--command` without a tool name skipped the shell analyzer | `Guard_CommandOption_AppliesShellAnalysis` | `CommandText_MeetsTheShellRules`, whose rows are all refusals the bug let through. The harmless commands sit apart in `HarmlessCommandText_IsAllowed` |
| DYD-2261, a lift held before it was made | `Lift_DoesNotHoldBeforeItWasMade` | `Lift_DoesNotHoldBeforeItWasMade`, through the diagnostic write |
| DYD-2255 hop 1, a `.git` folder without `HEAD` took the record | `DotGitWithoutHead_IsNoRepository` | `DotGitWithoutHead_IsNoRepository`, through the command |
| DYD-2272 round-4 blocker 3, the record followed `structure.root` | `OutsideGit_TheRecordIsOffLimitsWhateverTheDocsRoot` | `OutsideGit_RecordsUnderTheProjectsSystemFolder` (`handbook` row) |
| DYD-2278 round 6, the command lifted a path an enclosing checkout marks off-limits | `PathAnEnclosingCheckoutMarksUnderItsSystemFolder_IsRefused` | the same, unchanged |
| DYD-2262, a query read the record once | `Query_SeesALiftAppendedAfterItsFirstAnswer` | `PathLift_OpensThatOneFile`: each row asks before the lift and again after it |
| DYD-2268 round-3 blocker 4, the holding checkout's own rules; DYD-2272, the asking project's rules; DYD-2266 blocker 6, the holding checkout's `dydo/_system` | `WholeLift_NeverOpensWhatTheSiblingCheckoutMarksOffLimits`, `…TheAskingCheckoutMarksOffLimits`, `…OffLimits_InASiblingWorktree` (all `IsLifted` calls) | `WholeLift_LeavesWhatTheHoldingCheckoutHoldsOffLimitsClosed`, through the diagnostic write into a sibling worktree. In run1, before this theory existed, D02-D04 left both areas green. In run2, with it, D03 and D04 went red. D02 stayed green, and D07, which removes both of its paths, went red on the `dydo/_system` row |
| DYD-1898, deleted working directory; payload after 500 ms | `GuardPostWriteProcessTests` | `FromADeletedWorkingDirectory_…`, `APayloadThatArrivesLate_…` (both argv forms) |
| DYD-1892, a FIFO under `skills/` hung the read | the same | `AFifoUnderSkills_IsNotRead` |
| DYD-1895/1898, a FIFO `dydo.json` hung the check and its timeout spent a marker unseen | the same | `ACheckPastItsDeadline_ShowsWhatItFound` |
| DYD-1900, one project's marker fault cost another project's notice | the same | `AMarkerThatCannotBeWritten_CostsNoOtherCommentItsNotice` |

Dropped, because a guard-hook row already goes red for the bug (wide selection, plant table):

| Trap | Old row | Plant, red in |
|---|---|---|
| DYD-2265 blocker 6, the query opened an off-limits path under a whole lift or a forged line | `LiftQuery_NeverOpensOffLimits` | D01, `GuardHookLiftTests.WholeLift_HonoursAnEnclosingCheckoutsOffLimitsRule` and two more |
| DYD-2272 round-4 blocker 1, a nested worktree named from the outer root | `WholeLift_JudgesANestedWorktreesPathAgainstThatWorktree` | D05, `GuardHookLiftTests.LiftInTheMainCheckout_OpensARelativeWriteInANestedWorktree` and more |
| DYD-2272 round-4 blocker 4, projects told apart by case | `OutsideGit_WholeLift_TellsProjectsApartAsTheFilesystemDoes` | D06, `GuardHookLiftTests.OutsideGit_WholeLiftLeavesAProjectNamedInAnotherCaseClosed` |
| DYD-2277 round-5 blocker 3 and DYD-2278 round 6, an enclosing checkout's rules, the query side | `WholeLift_NeverOpensWhatAnEnclosingCheckoutMarksOffLimits`, `…UnderItsSystemFolder` | L26, `GuardHookLiftTests.WholeLift_HonoursAnEnclosingCheckoutsOffLimitsRule` and `…RuleUnderItsSystemFolder` |

Dropped with no named bug and no spec promise:

- `MalformedRecordLine_IsSkipped` (an edge row). A record the guard cannot read opens nothing:
  `GuardHookLiftTests.UnreadableRecord_OpensNothing`.
- `OutsideAProject_IsRefused`: no spec source says what the command does outside a project.
- `PathLiftOutsideTheTier_AnswersTheLiftQuery` and `WholeLift_AnswersTheLiftQueryForAnyPath`
  called `GuardLift.IsLifted` directly. No hook asks about a path outside the tier yet (DR 075 §10's
  lint-config check is unbuilt). The boundary keeps what the command does: `PathOutsideTheTier_IsRecorded`.
- `GitCommonDir_IsWhatGitReports_…`: the common dir is observed through the record of a lift made in a
  linked worktree, `LiftInALinkedWorktree_…` (plant L22).
- `PathLift_PrintsWhatOpensUntilWhenAndItsScope` asserted code text (`Open: dydo.json`); the new
  report row asserts the spec's items.

## Out of area, and where each cut goes

| Deleted rows | What they test | Goes to |
|---|---|---|
| `GuardAtCommandTests.HookLane_*` (PowerShell and `--host claude` Bash here-strings on stdin) | the shell reader on here-strings in a hook payload | guard-shell (DYD-3319); the spawned PowerShell deny stays as `GuardHookProcessTests.HereStringArgument_IsTextAndGetsAVerdict` for the argv lane |
| `GuardAtCommandProcessTests.GuardHookLane_HereStringOnStdin_IsDenied` | the same, spawned | guard-shell (DYD-3319) |
| `GuardIntegrationTests` stdin-hook rows beside the argument-mode ones | the hook | guard-hook, already rebuilt (DYD-1734) |

PR #474 (DYD-342, unmerged) adds a second post-write nudge in its own `GuardHook/` files and
touches none of this area's. No row here asserts that the lane carries only one nudge.

## Hermeticity

Every in-process case derives from `GuardHookCaseBase`: its project sits under `FixtureRoot`, the
setup refuses a `dydo.json` above it, and the homes, `XDG_CONFIG_HOME`, `GH_REPO` and every `GIT_*`
are swapped (`HostIsolation`). The spawned cases get the same set and run every process in a
folder of their own under `FixtureRoot`; the old post-write cases ran in the test runner's
directory, inside the repository. The rows add these inputs to the DYD-1734 checklist:

| Input | Read by | Fixture control |
|---|---|---|
| The working directory a lift runs from | the command: relative paths, the record's `cwd` | Every row that moves it stays inside its project or its own worktree under the scratch folder |
| Where the product resolves the record | `GuardLift`, after it collapses the path, a `\` included off Windows | Before every lift, `LiftAsync` asks `GuardLift` for the record folder of the project and path the command will use. The case stops unless that folder lies in the case's project or scratch folder (DYD-3359 blocker 1) |
| An ancestor git checkout | the lift: the record's place and the path's name | Each git row runs `git init` in its project, which git finds first. Every row that needs a folder outside every repository (outside git, a sibling worktree, a path outside the project) first asserts that none encloses it |
| The process clock and time zone | the record and the report | Record and report rows use a fixed clock in a fixed UTC+1 zone; the effect rows use the real clock and only ask "now" |
| A FIFO, `sh`, `mkfifo`, a deletable directory | the POSIX post-write cases: the deleted-directory `SkippableTheory` (2 rows), and the FIFO and deadline `SkippableFact`s (1 row each) | Skipped on Windows. No CI job that fails on a skip selects the class (`guard-windows` lists its classes) |
| The host's speed | the 4 s wait and the 5 s deadline | The payload lands at 3.5 s, after process start; the deadline row allows 5 s to 8.5 s. A host whose startup and exit take over 3.5 s fails the deadline row: a should under DYD-1781 |

Hostile runs, [the driver method of DYD-1734](./dyd-1734-guard-hook-rebuild.md#the-hermeticity-checklist).
Each hostile folder was built fresh under `/var/tmp/dyd3321-hostile/<run>`, listed, and listed again
after the area ran under the gate lock and the 8G cap. The hostile values reached the test host and
its children through a `.runsettings` file's `EnvironmentVariables`. These runs used the tree of
`12aee859c`.

| Run | The test host's environment | Area | Exit | Hostile folders after the run | Result |
|---|---|---|---|---|---|
| Ra | `TMPDIR` holds `{"structure":{"root":"foreign-dydo"}}` as `dydo.json` | 76 fail loudly at setup, naming `…/a/tmp/dydo.json` | 1 | unchanged | `run-1797498074357-e2ce1f35` |
| Rb | `TMPDIR` is a git checkout with one commit | 67 passed; 9 refuse at their own check, "a repository encloses the … folder" | 1 | unchanged | `run-1797498092719-4e15a6a8` |
| Rd | hostile `HOME`, `CLAUDE_CONFIG_DIR`, `CODEX_HOME` (settings naming the hostile root as `autoMemoryDirectory`), `XDG_CONFIG_HOME`, `GH_REPO`, `GIT_DIR` and `GIT_WORK_TREE` naming a foreign checkout, a `~/.gitconfig` with `init.defaultBranch`, `commit.gpgsign=true` and a failing `core.hooksPath` | 76 passed | 0 | one file added, `xdg/Reqnroll/userid` (Reqnroll's telemetry id); no hook marker | `run-1797498122216-b22250bb` |

- **Rb found one leak, now fixed.** On the first Rb run, `PathOutsideTheTier_IsRecorded`'s `../`
  row lifted a path outside its project in the repository holding it, the hostile checkout. It
  wrote `…/b/tmp/.git/dydo/guard-lift.log`. The row now refuses first when a repository encloses
  the temp folder (`12aee859c`), and the rerun above left the folder unchanged.
- **Rb's 9 refusals are by design.** Those rows need a folder outside every repository: the
  outside-git rows, the sibling-worktree rows and the outside-repository rows. Each checks for an
  enclosing repository before it writes anything. Under the DYD-1781 bar a temp folder inside a
  checkout is a host difference, not a sandbox escape.
- **Ra fails loudly, by design**, at `FixtureRoot`, before anything is allocated (DYD-1734 step 13).

## Counts and times

Same runner, `gap_check.py test --stack dotnet -- --filter <area>`, this host, 2026-12-17.

| | Cases (rows) | Test duration | Wall (facade) |
|---|---|---|---|
| Old area | 33 methods, 46 rows, in 3 classes | 9 s | 27 s |
| New area | 26 methods, 77 rows, in 3 classes (argument mode 7/34, lift 13/32, post-write process 6/11) | 14 s | 28 s |

The old area ran on `51d4bdaa8` (`run-1797495083817-df204a55`), the new one on `de817cfc3`
(`run-1797498753228-860c1f21`). The rows grew: the old area covered the lift and the post-write
process, and the carried-in argument-mode and `@` rows now sit here too.

The full suite on `12aee859c`: 4874 passed, 39 skipped (none in this area), 0 failed, 5 m 1 s test
duration, 317 s wall, exit 0 (`run-1797498201056-7fe176bc`). `de817cfc3` changed only one area
method after it, and the area ran green on it.

## Host refusals on the way

- The guard refused a chained `cd …/GuardHook && for …`. Its directory coaching was followed once:
  `cd` alone, then the identical listing.
- The guard refused a Python program on stdin that edited a test file. Its message prescribes
  the file tools; the same edits were made with them. The plant driver is a script file outside the
  repository.
- The guard refused the hostile-run loop for its variable expansion and prescribed literal paths.
  The identical loop ran once as a script file outside the repository, by its literal path.
- The guard refused a `cd` chained before the full-suite command and printed the command without
  it. That command ran once, as printed, from the repository root.
