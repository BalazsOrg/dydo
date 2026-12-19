---
area: project
type: reference
---

# DYD-3490 - Guard-routes L5: the merge routes

[DYD-3490](https://linear.app/bodnar-balazs/issue/DYD-3490) is leaf L5 of
[DYD-3320](https://linear.app/bodnar-balazs/issue/DYD-3320). It covers behaviours R30-R40 of
[dyd-1741-guard-routes-rebuild.md](./dyd-1741-guard-routes-rebuild.md), with the method of
[dyd-1734-guard-hook-rebuild.md](./dyd-1734-guard-hook-rebuild.md). The branch is
`dyd-3320-l5-merge-routes`, cut from `dyd-3320-guard-routes` at `6e416394`. The spec is
`dydo/understand/guard-system-enforcement.md`, Merge-route blocks, cited as **enf**, and DR 061
decisions 6-8. Traps come from `GuardMergeRouteTests.cs` at `1fed74fae`. This record is the
author's; it claims no independent review.

**B60: both halves are kept.** Guard-shell's L4 cut its B60 row to this file. Here it is R40: two
methods, one for each half (DYD-665).

## The class

`DynaDocs.Tests/Integration/GuardHook/GuardRoutesMergeTests.cs`, 20 methods, 160 rows. It derives
from `GuardHookCaseBase`, so `FixtureRoot` and `HostIsolation` apply.

Every row:
- drives `dydo guard` as a hook call: a PreToolUse payload on stdin, the answer read from stdout;
- builds its own checkout: `dydo init`, then `PushedRepository.Create`, with the bare origin in the
  case's scratch folder (`HostScratch/origin.git`), outside the project;
- runs its line under each envelope it names, top-level and again with `agent_id` (the worker
  lane), and reports every miss at once.

The envelopes are:
- Claude's Bash tool and PowerShell tool, both with `--host claude` as the installed hook calls
  them;
- Codex's `["bash","-lc",line]` and `["pwsh","-Command",line]`;
- a Codex bare argv array of the line's words.

None uses the guard's `--command` lane (DYD-3321's).

A refused row asserts the spec's text: the refusal names `dydo merge`, and push and default-branch
refusals also say `the default branch is the user's`. Expected values come from **enf** only.

## Rows

| R | Method | Rows | Envelopes | Job |
|---|---|---|---|---|
| R30 | `GhPrMerge_IsRefusedNamingDydoMerge` | 9: plain, `--auto`, a URL, `-R`/`--repo` before `pr`, `pr -R`, `.exe`, a path, upper case | all 5 | contract |
| R30 | `GhPrMerge_UnderAWindowsPath_IsRefusedInPowerShell` | 1: `C:\Tools\GH.EXE` | both pwsh | contract |
| R31 | `GhApiMergeEndpoint_IsRefusedNamingDydoMerge` | 10: `pulls/N/merge` (PUT, no method, GET, `{owner}/{repo}`), `merge-async`, `merges`, api.github.com and GHE URLs, a query string | all 5 | contract |
| R32 | `GhApiGraphQlMergeField_IsRefusedNamingDydoMerge` | 4: each field; `-f`, `-F`, `--raw-field`, `--raw-field=` | all 5 | contract |
| R33 | `DefaultBranchChange_IsRefusedAsTheUsers` | 7: `gh repo edit` forms; `gh api` PATCH as `-X`, `--method=`, `-XPATCH`, lower case, URL | all 5 | contract |
| R34 | `PushToTheDefaultBranch_IsRefusedAsTheUsers` | 29: dst of `src:dst`; `refs/heads/`; any case; `--force-with-lease`; a second refspec; `--`; `--tags` with a refspec; `git -C .`; globs; `--all`, `--branches`; origin/HEAD named `trunk`; `HEAD`/`@`/no refspec on main; no refspec with upstream main; `git -C wt` on main | all 5 | contract |
| R34 | `PushToAnotherBranch_Passes` | 16: the twins. Same lines where git names another branch; `--tags`, `-o`, `-c`; DYD-1-x after merging its `feature/f` (the conflicted merge's local push) | all 5 | contract |
| R35 | `PushOfHead_InACallDirectoryOnMain_IsRefused` | 2: Codex `workdir`, Claude payload `cwd` | all 5 | contract |
| R35 | `PushOfHead_ThroughABackslashGitDashCTreeOnMain_IsRefused` | 1: `git -C w\t` | all 5 | trap DYD-739 |
| R35 | `UnreadableGitState_BlocksOnlyANamedDefault` | 10: outside git, detached HEAD, a missing `-C` tree; pass unless a default is named | all 5 | contract |
| R36 | `LookAlikeOrOrdinaryWork_Passes` | 26: `gh pr view`, `--help`/`-h`, quoting commit, `grep` patterns, ordinary pushes, GETs, `merged`, PATCH without `default_branch`, repo edit help | all 5 | contract |
| R36 | `BashData_Passes` | 7: comment, heredoc, escaped quotes, a backslash-newline continuation on a branch whose upstream is main | both bash | contract |
| R36 | `BashRouteThatRuns_IsRefused` | 5: `&&`, newline, `$(...)` in double quotes, backticks, `;` | both bash | contract |
| R36 | `PowerShellRouteThatRuns_IsRefused` | 9: CR, curly quotes, caret, backtick continuation | both pwsh | contract |
| R36 | `DydoMerge_Passes_InTheWorkerLaneToo` | 1 | all 5 | contract |
| R37 | `WrappedRoute_IsReadAndRefused` | 13: `bash -c`, `sh -c`, `eval`, `pwsh -Command`, `cmd /c`, `env -S`, `env VAR=`, `sudo`, `ssh`, `watch`, `timeout`, `nohup`; `bash -c 'git push'` with upstream main | Claude bash, Codex bash, bare argv | contract |
| R39 | `ForcePushToMain_IsTheDangerousPatternsRefusal` | 1 | Claude bash | contract |
| R39 | `MergeRoute_WithAMatchingNudge_RefusesEveryTryAndArmsNoWarn` | 4: a block nudge and a warn nudge on the same words, three tries each, the warn marker never written | Claude bash | trap DYD-386 |
| R40 | `BacktickCrlfInsideAWord_BeforeARoute_IsRefusedInPowerShell` | 2: ``x`\r\ngh pr merge 5``, ``x`\r\ngit push origin main`` | both pwsh | trap DYD-665 |
| R40 | `BacktickCrlfBetweenWords_BeforeARoute_PassesInPowerShell` | 3: ``echo x `\r\n…``, ``echo 'x'`\r\n…``, ``echo "x"`\r\n…`` | both pwsh | trap DYD-665 |

**R38**, every refusal's text and every caller under Bash, PowerShell and Codex argv, has no
method of its own. Every refused row above asserts it, top-level and in the worker lane.

**Job tags.** Each method carries one `Job` trait: `contract:` quoting **enf**, or `trap:` naming
the bug.

## Traps ported and dropped

Ported from `GuardMergeRouteTests` at `1fed74fae`. DYD-739, DYD-665 and DYD-386 are bugs, each
named as `trap:` in its method's Job. DYD-425 is the merge routes' Feature, and the other items are
spec coverage.
- **DYD-739**: the backslash `git -C` tree, and its review twins (an escaped quote and a
  backslash-newline stay bash's) in `BashData_Passes`.
- **DYD-665**: both halves of B60.
- **DYD-386**: the ordering. It is split into a block row and a warn row so each has its own plant.
- **DYD-425 parity**: another program's arguments are data in a bare argv array.
- **The old `RouteReadings` rows**: PowerShell CR, curly quotes, caret, continuation; bash
  substitutions; the `--help` and look-alike rows.

Dropped:
- **The old `RawMerge` reason parts** `--match-head-commit`, `--match-base-commit`,
  `git ls-remote origin refs/heads/<base>` and `baseRefOid`. They pin code text that **enf** does
  not promise. The rows assert only `dydo merge` and `the default branch is the user's`.
- **The B60 rows' unknown-shell `--command` lane.** It is DYD-3321's. B60 here runs in both
  PowerShell lanes and both callers.
- **`EncodedCommand_InAGitTree_IsDenied`.** It is an accepted residual of this check, and its
  refusal is the PR-ready check's (L1/L2).
- **`git push origin +HEAD:refs/heads/Master` and `git push --mirror`.** Both are refused first by
  the dangerous-pattern check (archive-before-delete: "Force push or remote branch deletion",
  "Destructive Git deletion"). So the merge-route reading of `+` and of `--mirror` cannot be seen
  at the hook. `HEAD:refs/heads/Master` replaces the first.
- **`gh api`, `git` and `gh repo view o/r` alone.** No realistic bug reaches them that the
  look-alike rows miss.
- **`PushedProjectTemplates`.** It allocates under `Path.GetTempPath()`, not `FixtureRoot`, and
  builds with the process directory moved. Each row builds its checkout in its own `TestDir`
  instead. L5 does not use it (G6).

## Hermeticity

The DYD-1781 bar applies: a blocker only where a test could write outside its sandbox. Every write
lands under `FixtureRoot`:
- the project and its checkout, in `TestDir`;
- the bare origin, in the case's scratch folder;
- the guard's markers, in the project.

Inputs the merge-route check reads, and how they are controlled:
- **`HOME`, `GH_REPO`, `XDG_CONFIG_HOME` and every `GIT_*`.** `HostIsolation` swaps or clears
  them. The merge-route git calls (`GitRunner.Run`) inherit the cleared environment.
- **An ancestor checkout.** Every in-repo row's own `.git` is found first. The outside-git rows set
  `GIT_CEILING_DIRECTORIES` to the project's parent and assert that git finds no repository. The
  class re-implements `IAsyncLifetime.DisposeAsync` to restore it before the base restores the
  rest.
- **`SHELL`.** It is not read: no row sends a Codex call by shell tool name. Codex calls are
  envelopes or argv, whose dialect is the envelope's.
- **System git config.** Not controlled (machine-wide).

Hostile run, `/tmp/l5-hostile/setup.sh`, kept out of the repo. The test host got these through a
`.runsettings` `EnvironmentVariables` block:
- `TMPDIR` inside a git checkout on `main`;
- `GIT_DIR` and `GIT_WORK_TREE` naming a foreign checkout on `master`;
- `GH_REPO=hostile-owner/elsewhere`;
- a `HOME` whose `.gitconfig` sets `init.defaultBranch=hostile-trunk`, `commit.gpgsign=true` and
  `push.default=matching`.

Result: 160 passed, exit 0, and the hostile folders' listing was unchanged before and after.

**Gap.** I meant to prove that the hostile `TMPDIR` reached the host by planting a `dydo.json` in
it, which should make every row fail loudly. The guard refused that write: `dydo.json` is a
protected path. The step stopped there. DYD-1734's Ra and H1 runs showed the same `.runsettings`
route reaching the host.

## Plants

A driver kept out of the repo (`/tmp/l5-plants/driver.py`) handles each plant:
1. applies one exact source edit;
2. runs the class through `run_tests.py` under the 8G cap;
3. records the failed methods;
4. restores the bytes.

After all 49, the product tree was clean. Every plant went red; none was left green.

Three plants first broke the build and were rewritten so they compiled, then reran red: P03 and
P04 (S3358, nested ternary) and P30 (IDE0060, unused parameter). P39 first stayed green: the merge
refusal names `dydo merge` on three lines, and the plant changed two. The fixed plant changes all
three and goes red.

Each row below gives the plant, then the methods it turned red.

| # | Plant | Red |
|---|---|---|
| P01 | `gh pr merge` no route | GhPrMerge, WindowsPath, every merge row through wrappers, substitutions, PowerShell, B60, nudge |
| P02 | gh only by its bare name | GhPrMerge (`.exe`, path, case), WindowsPath |
| P03 | bare argv path reads nothing | every refusal method's `codex-argv` rows |
| P04 | Codex envelope path reads nothing | every refusal method's `codex-bash`/`codex-pwsh` rows, B60 |
| P05 | the worker lane skips the check | 14 refusal methods; 403 misses, all `wkr-routes-l5` |
| P06 | top-level skips the check | the same 14; 403 misses, all top-level |
| P07 | `merge-async` | GhApiMergeEndpoint |
| P08 | `merges` | GhApiMergeEndpoint |
| P09 | the REST URL form | GhApiMergeEndpoint |
| P10 | a GET passes | GhApiMergeEndpoint |
| P11 | `enablePullRequestAutoMerge` | GhApiGraphQlMergeField |
| P12 | `mergeBranch` | GhApiGraphQlMergeField |
| P13 | `mergePullRequest` | GhApiGraphQlMergeField |
| P14 | `repo edit` no route | DefaultBranchChange, WrappedRoute (`ssh`) |
| P15 | PATCH matched case-sensitively | DefaultBranchChange |
| P16 | the repo URL form | DefaultBranchChange |
| P17 | `default_branch` not read | DefaultBranchChange |
| P18 | `master` not a default name | PushToTheDefaultBranch, UnreadableGitState, WrappedRoute |
| P19 | default names case-sensitive | PushToTheDefaultBranch |
| P20 | origin/HEAD's name ignored | PushToTheDefaultBranch (`trunk`) |
| P21 | src read instead of dst | PushToTheDefaultBranch, UnreadableGitState, WrappedRoute, BashRouteThatRuns, PowerShellRouteThatRuns |
| P22 | `refs/heads/` kept | PushToTheDefaultBranch |
| P23 | `@` not the current branch | PushToTheDefaultBranch |
| P24 | globs not matched | PushToTheDefaultBranch |
| P25 | `--all`, `--branches` | PushToTheDefaultBranch |
| P26 | upstream ignored | PushToTheDefaultBranch, WrappedRoute |
| P27 | no upstream resolves nothing | PushToTheDefaultBranch, PushOfHead_InACallDirectory |
| P28 | `--tags` drops named refspecs | PushToTheDefaultBranch |
| P29 | the `git -C` tree ignored | PushToTheDefaultBranch, Backslash |
| P30 | DYD-739: the -C word only as bash reads it | Backslash |
| P31 | Codex `workdir` ignored | PushOfHead_InACallDirectory |
| P32 | the call directory is the project root | PushOfHead_InACallDirectory |
| P33 | unreadable state reads as `main` | UnreadableGitState |
| P34 | `--help` is a route | LookAlikeOrOrdinaryWork |
| P35 | substitutions not read | BashRouteThatRuns |
| P36 | wrapper strings not read | WrappedRoute |
| P37 | bare argv words read as lines (the PR-ready rule) | LookAlikeOrOrdinaryWork, and 9 more |
| P38 | `dydo merge` read as a route | DydoMerge |
| P39 | the merge refusal without `dydo merge` | every merge-refusal method |
| P40 | default-change refusal not the user's | DefaultBranchChange |
| P41 | default-change refusal without `dydo merge` | DefaultBranchChange, WrappedRoute |
| P42 | push refusal not the user's | PushToTheDefaultBranch, both PushOfHead methods |
| P43 | push refusal without `dydo merge` | every push-refusal method |
| P44 | merge routes before the dangerous patterns | ForcePushToMain |
| P45 | block nudges before merge routes | MergeRoute_WithAMatchingNudge (block rows) |
| P46 | DYD-386: warns before merge routes | MergeRoute_WithAMatchingNudge (warn rows, `BLOCKED: L5 nudge.` on try 1) |
| P47 | B60: a backtick CR inside a word continues | BacktickCrlfInsideAWord |
| P48 | B60: a backtick CR between words ends the line | BacktickCrlfBetweenWords |
| P49 | B60: after a quoted argument counts as inside a word | BacktickCrlfBetweenWords (the quoted rows) |

Every refusal path has a plant: the string path, the envelope path, the bare-argv path, the worker
lane and the top-level lane.

## Counts and times

On this host, through `run_tests.py`, with the filter `FullyQualifiedName~GuardRoutesMergeTests`:

| | Cases | Test duration |
|---|---|---|
| Old `GuardMergeRouteTests` at `1fed74fae` | 24 methods; `RouteReadings` alone had 51 rows | not rerun |
| New `GuardRoutesMergeTests` | 20 methods, 160 rows, 0 skipped | 29 s |

The full-suite result is in the DYD-3490 return comment.

## Accepted residuals

One line each, from **enf**:
- An `-EncodedCommand`, or nesting past eight wrappers, is not decoded; the PR-ready check refuses it unread in a git tree.
- A GraphQL query or API body read from a file or stdin is not read.
- Aliases, functions, scripts and unrecognised programs are not followed.
- A push destination only git config sets (`remote.<name>.push`, `push.default`) is judged by the rules above alone.

## For L7

- **`ci.yml`.** Add `GuardRoutesMergeTests` to `GUARD_CLASSES`. The rows are written to pass on
  Windows: the bash-only data rows exclude no lane, since Claude's hook is called with
  `--host claude`. But no Windows run was made here.
- **Shared test bases.** No change needed.
- **G6.** L5 does not use `PushedProjectTemplates`.
