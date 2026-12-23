---
area: project
type: reference
---

# DYD-3488 - Guard-routes L3: the dydo pr-ready command

[DYD-3488](https://linear.app/bodnar-balazs/issue/DYD-3488) is leaf L3 of
[DYD-3320](https://linear.app/bodnar-balazs/issue/DYD-3320), behaviours R17-R21 of
[the area record](./dyd-1741-guard-routes-rebuild.md). It follows the method in
[dyd-1734-guard-hook-rebuild.md](./dyd-1734-guard-hook-rebuild.md). Branch
`dyd-3320-l3-pr-ready-command`, cut from `dyd-3320-guard-routes` at `6e416394`. Traps were read
from `1fed74fae`, and the carried-in feature from `29a6af33c^`. Spec:
`dydo/reference/dydo-commands-delivery.md`, `dydo pr-ready` (**delivery**). This record is the
author's; it claims no independent review.

## Files

All under `DynaDocs.Tests/Integration/GuardRoutes/`:

- `GuardRoutesPrReadyCase.cs` is one row's fixture. It builds on the docs rebuild's `DocsCase`, which
  stays unchanged. Each row gets a fresh dydo project under `FixtureRoot`, with a scratch HOME, an
  empty global git config, no system config, and every `GIT_*` variable cleared (`DocsIsolation`).
  The project is committed on `feature` and pushed with `-u` to a local bare origin. Unlike
  `DocsCase.Publish`, it adds nothing to `.gitignore`, so git ignores only what the project says.
  `Clone`, `NestedRepository` and `OutsideGit` build the other trees a row needs.
- `PrReadyRun.cs` holds the run's exit code and streams. `AssertReady` checks for exit 0, exactly one
  `ready:` line, and no `not ready:` line. `AssertNotReady(n)` checks for exit 1, exactly n
  `not ready:` lines on stderr and none on stdout, and no `ready:` line.
- `GuardRoutesPrReadyTreeTests.cs` covers R17-R19 and R21: 13 methods, 26 cases.
- `GuardRoutesPrReadyBodyTests.cs` covers R20: 7 methods, 34 cases.

Every case runs `dydo pr-ready …` through `DydoCli`, the registered command tree, the way
`Program.cs` runs an agent's command line. The working directory is the row's tree unless the row
moves it. Each method carries one `Job` tag. Every row's answer depends on git, so every row builds
its own checkout and its own local bare remote. No row creates a container network.

## Rows

### Tree (`GuardRoutesPrReadyTreeTests`)

| # | Method | Cases | What it pins (expected values from delivery) |
|---|---|---|---|
| R17 | `TheTreeChecked_IsTheCurrentDirectoryOrThePath` | 7 | No path checks the working directory: dirty there is not ready, and a dirty other tree is ignored. `<path>` checks that tree, absolute or relative, whatever the working directory holds. A path to a folder inside the tree checks the whole tree. A clean, pushed git worktree of a dirty checkout is ready. |
| R17 | `StagedUnstagedAndUntracked_AreEachAProblem` | 1 | One file of each kind gives three `not ready:` lines, each naming its file. |
| R17 | `AStagedRename_IsOneProblem` | 1 | Trap (below): one problem, naming the new path. |
| R17 | `ABodyFileInTheWorkspace_IsNoUntrackedFile` | 1 | On a `dydo init` project with no fixture ignore line, `--body dydo/agents/workspace/pr-body-DYD-1.md` is ready. |
| R17 | `HeadWithoutItsUpstream_IsNotReady` | 4 | No upstream, ahead, behind (after a fetch), diverged: one problem each. |
| R17, R21 | `AMovedOrigin_IsNotFetched` | 1 | Another clone pushes `feature` and `base` (which local `origin/HEAD` names). The tree is still ready, its refs are unchanged, and the new commit is absent locally. |
| R18 | `OutsideAGitWorkTree_IsNotReady` | 2 | A folder no work tree holds, as `<path>` or as the working directory: one problem. |
| R18 | `AnUnparsableDydoJson_IsOneProblem` | 2 | Trap DYD-1743 (below), docs root `dydo` and `manual`: one problem, naming `dydo.json`. |
| R18 | `AnUnparsableDydoJsonOnlyTheWarningScanReads_IsAProblem` | 1 | A clean, pushed repository nested in a project whose `dydo.json` does not parse. The tree check reads no config there, so the warning scan alone meets it: one problem, naming `dydo.json`. Added after plant P04 left the area green. |
| R19 | `EveryProblem_IsListed` | 1 | Three tree problems and a body with no key and no section give five lines on stderr. |
| R19 | `AllHolding_PrintsOneReadyLine` | 2 | With and without `--body`: exit 0, one `ready:` line. |
| R21 | `AWarning_IsNoProblem` | 1 | A stale `explains:` warning beside an untracked file: one `not ready:` line, for the file. The warning is printed and does not count. |
| R21 | `WarningsForAPath_AreThatTreesWarnings` | 2 | `dydo pr-ready <tree>` and `<tree> --base seed`, run from a clean clone that has neither `origin/HEAD` nor `seed`. The warning names the tree's stale path. |

### Body (`GuardRoutesPrReadyBodyTests`)

| # | Method | Cases | What it pins |
|---|---|---|---|
| R20 | `AParsablePass_IsReady` | 17 | Rubric `code`, `docs`, `merge`. All four colon combinations of `candidate`/`base`. A backticked SHA. A 40-digit and an uppercase SHA. Extra fields around the read ones. Hyphen, en dash, em dash, and an em dash with no spaces. No base, `base nope`, a 6-digit base and a 41-digit base: an absent or unparsed base does not invalidate. None of the SHAs exists in the repository. |
| R20 | `AnEmDashLineUnderAnotherProjectsKey_IsReady` | 1 | Trap DYD-391 (below). |
| R20 | `AFencedPass_IsReady` | 2 | A ```` ```text ```` fence, with LF and with CRLF lines. |
| R20 | `AnUnusablePass_IsRefusedWithTheExpectedForm` | 9 | Prose only; no fields; base only; rubric `spec`; a 6-digit, `…0g` or 41-digit candidate; `Checks: candidate …`, which is not after a semicolon; a `FAIL` line. Each gives one problem that holds `PASS - rubric/type: code; candidate <SHA>; base <SHA>`. |
| R20 | `APassBelowTheSection_IsRefused` | 1 | A PASS under a later `## Notes` is outside the section, because delivery says pr-ready uses the merge parser. |
| R20 | `ABodyMissingItsKeyOrSection_IsOneProblem` | 3 | No ticket key; no section; a `###` heading is not the section. |
| R20 | `AMissingBodyFile_IsNotReady` | 1 | `--body` naming no file: exit 1, at least one `not ready:` line. |

Grammar only: every accepted row uses SHAs that name no commit, so a resolve, HEAD-match or ancestry
check would refuse them (P20, P21).

## Carried in

`review-pass-grammar.feature`, its `pr-ready` half (DYD-618, DYD-624; deleted in `29a6af33c`). The
merge half stays with DYD-3327. The four separator rows (`space`/`colon` × `space`/`colon`), the two
optional-base rows (no suffix; `; base nope`) and the prose-only row are now `AParsablePass_IsReady`
and `AnUnusablePass_IsRefusedWithTheExpectedForm` cases. The contract does not mark them for Gherkin,
so they are `[Theory]` rows.

## What ExplainsTests already pins (R21)

`ExplainsTests` (docs rebuild) already pins these, so L3 does not repeat them:

- the default `origin/HEAD`;
- an explicit `--base` replacing it;
- the merge base;
- a missing base warning without blocking;
- every touched path, deleted and renamed ones too;
- the quiet cases.

L3 adds what it misses:

- warnings on the not-ready side (`AWarning_IsNoProblem`);
- warnings and the base belonging to `<path>`'s tree, not the working directory's;
- nothing fetched (`AMovedOrigin_IsNotFetched`).

The committed changelog-evidence part of the tree check is `ChangelogEvidenceTests` (docs rebuild,
DYD-1206). It is not in R17-R21.

## Traps ported and dropped

DYD-391, DYD-618, DYD-624 and DYD-1743 are bugs, each named as `trap:` in its method's Job; the
staged rename is a trap with no ticket. The other rows are spec coverage from delivery.

| Old row (`1fed74fae`) | Here |
|---|---|
| `PrReadyCommandTests.ReviewLineWithAnEnOrEmDash_IsReady` (DYD-391, LC#473's em-dash line under `LC-1111`) | Ported verbatim: `AnEmDashLineUnderAnotherProjectsKey_IsReady`; the en dash and no-space em dash are `AParsablePass_IsReady` rows. |
| `PrReadyCommandTests.MalformedConfig_IsNotReady` (DYD-1743, roots `dydo` and `manual`) | Ported: `AnUnparsableDydoJson_IsOneProblem`, now also asserting one line (the two readers' union). |
| `PrReadyCommandTests.StagedRename_NamesOnlyTheNewPath` | Ported: `AStagedRename_IsOneProblem`. The `-z` rename source read as its own entry gave a second, unstaged line (P25). |
| `PrReadyCommandTests.UnusablePass_IsNotReady` (DYD-618, 9 rows) | Ported as `AnUnusablePass_*`; the 3-digit candidate became the 6-digit boundary. |
| `PrReadyCommandTests.CanonicalAndColonFields_AreReadyWithoutResolvingCommits` (DYD-624) | The colons, backticks, uppercase SHAs, CRLF, no-space em dash and unresolved SHAs are ported. Dropped: the uppercase rubric `Code`, the `## INDEPENDENT REVIEW` heading and leading spaces before `PASS`. Delivery does not say whether case or indentation matters, so no expected value comes from the spec. |
| `PrReadyCommandTests.IgnoredFile_DoesNotCount` | Replaced: the old row's ignore line came from its own fixture. `ABodyFileInTheWorkspace_IsNoUntrackedFile` relies on the line `dydo init` writes (P43). |
| `PrReadyCommandTests.UnpushedCommit_NamesTheUpstream` | Kept the state (`ahead`); dropped the text `origin/feature (1 ahead, 0 behind)`, which delivery does not give. |
| `PrReadyCommandTests` clean, good body, dirty tree, no upstream, not git, no key, no section, no PASS block, every problem | Rebuilt from delivery as the rows above. |
| `GuardPrReadyTests` | Every row is the guard's: L1, L2 and L4. Its DYD-1743 worktree row is L2's, and `dydo pr-ready --body f && gh pr create -F f` is L4's (R25). None is in L3's scope. |

## Plants

A driver kept outside the repo (`/tmp/dyd3488-plants/driver.py`) runs each plant. It applies one
exact source edit and checks that the anchor occurs once. It then runs `FullyQualifiedName~GuardRoutesPrReady`
through `run_tests.py` under `systemd-run … MemoryMax=8G -p MemorySwapMax=0`, records the red tests
and their messages, and restores the bytes. After every batch, `git status` on `Commands` and
`Services` was clean. 44 plants: each one is red for the reason in its row, as an assertion
failure, not a build error.

| Id | Plant | Red |
|---|---|---|
| P01 | `<path>` ignored, working directory used | TheTreeChecked, OutsideAGitWorkTree, WarningsForAPath, OnlyTheWarningScanReads |
| P02 | Outside git is no problem | OutsideAGitWorkTree (both) |
| P03 | `--body` never checked | AnUnusablePass, KeyOrSection, PassBelowTheSection, MissingBodyFile, EveryProblem |
| P04 | Warning scan's `InvalidDataException` swallowed | OnlyTheWarningScanReads (green before that row existed) |
| P05 | `Union` replaced by concatenation | AnUnparsableDydoJson (`dydo` root: two lines) |
| P06 | `not ready:` lines on stdout | every not-ready row (29) |
| P07 | Not ready exits 0 | every not-ready row (29) |
| P08 | No-body ready line lacks `ready:` | AllHolding, TheTreeChecked, AMovedOrigin, WarningsForAPath |
| P09 | Body ready line lacks `ready:` | AllHolding, AParsablePass, Fenced, EmDash, Workspace |
| P10 | Missing body file is no problem | AMissingBodyFile |
| P11 | Ticket key not required | KeyOrSection, EveryProblem |
| P12 | Ticket key must be `DYD-` | AnEmDashLineUnderAnotherProjectsKey |
| P13 | Missing section is no problem | KeyOrSection, EveryProblem |
| P14 | Any rubric | AnUnusablePass (`spec`) |
| P15 | Missing candidate accepted | AnUnusablePass (5) |
| P16 | `FAIL` counts | AnUnusablePass (`FAIL`) |
| P17 | Warnings count as problems | AWarning, WarningsForAPath |
| P18 | Warnings read from the working directory | WarningsForAPath (both) |
| P19 | Base required | AParsablePass (4 baseless or unparsed) |
| P20 | Candidate resolved in the repository | every accepted body row (24) |
| P21 | Candidate matched to HEAD | every accepted body row (24) |
| P22 | Untracked files ignored (`--untracked-files=no`) | StagedUnstagedAndUntracked, TheTreeChecked, EveryProblem, AWarning |
| P23 | Staged changes ignored | StagedUnstagedAndUntracked, AStagedRename, EveryProblem |
| P24 | Unstaged changes ignored | StagedUnstagedAndUntracked, EveryProblem |
| P25 | Rename source read as an entry (the trap) | AStagedRename |
| P26 | Status scoped to `<path>` (`-- .`) | TheTreeChecked (folder in the tree) |
| P27 | No upstream is no problem | HeadWithoutItsUpstream (no upstream) |
| P28 | Behind ignored | HeadWithoutItsUpstream (behind) |
| P29 | Ahead ignored | HeadWithoutItsUpstream (ahead) |
| P30 | `git fetch` before the upstream read | AMovedOrigin |
| P31 | `git fetch` before the `explains:` base read | AMovedOrigin (refs changed) |
| P32 | A `###` heading is the section | KeyOrSection (`###`) |
| P33 | Section runs to the end of the body | APassBelowTheSection |
| P34 | CRLF heading not read (`\r?` dropped) | AFencedPass (CRLF) |
| P35 | Hyphen only | AParsablePass (3 dash rows), EmDash |
| P36 | Dash needs spaces | AParsablePass (no-space em dash) |
| P37 | No colon after `candidate` | AParsablePass (2 colon rows) |
| P38 | No backtick on the candidate | AParsablePass (backticked) |
| P39 | 6 hex digits accepted | AnUnusablePass (6-digit) |
| P40 | 41 hex digits accepted | AnUnusablePass (41-digit) |
| P41 | No word boundary after the SHA | AnUnusablePass (`…0g`, 41-digit) |
| P42 | `candidate` field without a semicolon | AnUnusablePass (`Checks:`) |
| P43 | `dydo init` ignores `agents-x/`, not `agents/` | ABodyFileInTheWorkspace |
| P44 | Lowercase hex only | AParsablePass (uppercase) |

P01, P04 and P05 were rerun after the P04 row was added; P02 after the `OutsideGit` fix below;
P44 with its row. P01's first edit did not compile (a constant-pattern error in the plant, not the
test), and its corrected edit is the one recorded.

Two code paths are covered twice. P04's two-root trap rows stay green under P04, because the tree
check's changelog read reports the same `dydo.json`. Planting only that read's catch would leave
them green the same way, since the scan still reports it. The scan-only row closes the first case.
Each reader alone is enough for the trap rows, so neither plant is a lost protection there.

## Hermeticity

Inputs follow the DYD-1734 checklist. Where it differs:

| Input | Control | Proved by |
|---|---|---|
| A `dydo.json` at or above the temp folder | `FixtureRoot` refuses it (via `DocsCase`) | Ra |
| A `.git` above the fixture | Each row has its own checkout. `OutsideGit` sets `GIT_CEILING_DIRECTORIES` to the row's scratch folder, which the product's inherited-env git honours, and restores it on dispose. Its self-check passes the ceiling explicitly, because `RunIsolated` strips every `GIT_*` variable. | Rb |
| HOME, `XDG_CONFIG_HOME`, git's global and system config, `GIT_*` | `DocsIsolation`: scratch HOME, `GIT_CONFIG_GLOBAL` an empty file, `GIT_CONFIG_NOSYSTEM=1`, the rest cleared | Rd |
| `SHELL` | `DocsIsolation` sets `dydo-test-no-shell`. pr-ready reads no shell, and L6's Codex `SHELL` detail does not apply | none needed |
| `GH_REPO`, `CLAUDE_CONFIG_DIR`, `CODEX_HOME` | Not read by `dydo pr-ready` | none needed |

The runs used the DYD-1734 method. A `.runsettings` file gave the hostile values to the test host
only, and each run's command was the area filter plus `--settings`. The folders, under
`/var/tmp/dyd3488-hostile/<run>`, were listed before and after the runs. They ran on this branch's
working tree over `6e416394`, before the uppercase-hex row was added (59 rows).

| Run | The test host's environment | Result | Hostile folders after |
|---|---|---|---|
| Ra | `TMPDIR` holds `{"structure":{"root":"foreign-dydo"}}` as `dydo.json` | Exit 1: all 59 fail at setup, as designed: `a dydo.json at …/a/tmp/dydo.json sits above the temp folder` | unchanged |
| Rb | `TMPDIR` is a git checkout with one commit | Exit 0, 59 passed | unchanged |
| Rd | Hostile `HOME` and `XDG_CONFIG_HOME` with a `.gitconfig` (`init.defaultBranch`, `commit.gpgsign=true`, a `core.hooksPath` whose hooks fail and leave a marker, `status.showUntrackedFiles=no`, a hostile fetch refspec); `GIT_DIR`/`GIT_WORK_TREE` naming a foreign checkout; `GIT_CEILING_DIRECTORIES=/nonexistent` | Exit 0, 59 passed | Only Reqnroll's `xdg/Reqnroll/userid` added; no hook marker |

Rb's first run failed 2 rows, both at the `OutsideGit` self-check. The check stripped the ceiling,
so it found the hostile checkout above the fixture. It failed loudly before `dydo` ran, so no row
gave a wrong answer. The self-check now passes the ceiling, and the rerun above is green.

## Findings and gaps

- **No product bug.** Every plant went red against the code as it is. No Bug ticket was filed.
- **`ci.yml`:** no change is needed for L3. The classes run on Linux CI in the whole suite. If L7
  wants pr-ready proved on Windows, `GuardRoutesPrReadyTreeTests` and `GuardRoutesPrReadyBodyTests`
  can join `GUARD_CLASSES`; nothing in them is platform-specific. That is L7's call.
- **Shared bases:** unchanged. `DocsCase`, `DocsIsolation` and `FixtureRoot` are used as they are.
  `PushedRepository` and `PushedProjectTemplates` are not used (G6 stays with L7).
- **Must-read:** the code-writer skill names `dydo/guides/coding-standards.md`, which does not exist
  in this tree.
- **Refusals:** four, each for its form only, before it ran. A Python program on stdin was refused,
  and the file tools did the same edit. A `$PWD` argument was refused, and the same command ran with
  the literal path. An inline `python3 -c` was refused, and the same read ran as a script file.
  `dotnet run -- check` was refused, and the installed `dydo check` checked this record. After each
  one, the target file or the run's output was checked.

## Counts and times

The old scope was `PrReadyCommandTests`: 16 methods, 30 cases, plus the 7 `pr-ready` scenario rows of
`review-pass-grammar.feature`, which also drove merge. L3 has 20 methods and 60 cases. The two classes
run in 2-5 s of test time, each case building its own checkout and bare remote. The whole suite,
through `run_tests.py` under the 8G cap on this branch's tree: 3972 passed, 39 skipped, 0 failed,
exit 0 (6 min 50 s).
