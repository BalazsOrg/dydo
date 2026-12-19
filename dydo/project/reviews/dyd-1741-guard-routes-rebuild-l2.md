---
area: project
type: reference
---

# DYD-3487 - Guard-routes L2: the PR-ready check's tree, repository and refusal

[DYD-3487](https://linear.app/bodnar-balazs/issue/DYD-3487) is leaf L2 of
[DYD-3320](https://linear.app/bodnar-balazs/issue/DYD-3320). It covers R10-R16 of
[the area record](./dyd-1741-guard-routes-rebuild.md) and follows the method in
[dyd-1734-guard-hook-rebuild.md](./dyd-1734-guard-hook-rebuild.md). Branch `dyd-3320-l2-pr-tree`,
cut from `dyd-3320-guard-routes` at `6e416394594960c2dee19dd40d2395bfcb69eafd`. This record is
the author's; it claims no independent review.

## The class

`DynaDocs.Tests/Integration/GuardRoutes/GuardRoutesPrTreeTests.cs`, a `GuardHookCaseBase`, so
every case gets the shared scratch homes and has `GH_REPO` and every `GIT_*` cleared. Every row
drives `dydo guard` as a PreToolUse hook call on stdin and reads the answer as a host does.

Every row whose answer git decides builds its own checkout in its own project: `dydo init`, then
`PushedRepository.Create` commits it on `feature` and pushes to a local bare `origin.git`. The
origin's fetch URL is then set to `https://github.com/Acme/LC.git`, and its push URL stays on the
bare remote. So `git remote get-url origin` names a GitHub repository, real pushes still land
locally, and the upstream is the local remote-tracking ref. The one row that needs a fetch to be
possible (R10, "remote moved") keeps the bare remote as its fetch URL. No row reaches the network.

Lanes: Claude's `Bash` top level, the same call with `agent_id` (the worker lane), Claude's
`PowerShell`, a Codex envelope `["bash","-lc",script]` and a Codex bare argv array (`exec`, with a
`turn_id`).

## Rows

| Behaviour | Method | Rows | What the rows pin |
|---|---|---|---|
| R10 | `TreeState_DecidesAPrCall` | 22 | clean, untracked, unstaged, staged, ahead, behind and no upstream, each in Bash and the worker lane; clean and untracked in PowerShell, the Codex envelope and Codex argv. "Remote moved, tracking ref not": another clone pushes to the bare origin, so a fetch would put HEAD behind. The local ref matches, so the call passes. A refusal names the problem and its path, the tree, and `dydo pr-ready`. |
| R11 | `CallDirectory_IsTheTreeChecked` | 15 | Main is dirty and `wt` is a clean pushed worktree. The tool input's cwd beats the payload's cwd and Codex's workdir, in both directions. The workdir beats the payload's cwd. A relative workdir or tool cwd resolves under the payload's cwd. A subdirectory's tree is its repository's. With no cwd, a blank cwd, or Codex sending none, the tree is the project root, and the refusal says "project root". Blank tool-cwd and workdir values fall through to the payload's cwd. The process runs in `nested`, a clean checkout of its own, so a fallback to the process directory would pass. |
| R12 | `NamedBranch_IsCheckedInEveryTreeHoldingIt` | 23 | A value that only looks like a head flag (`--title -H topic`, `--body --head topic`) and gh's flags before the verb (`gh -H topic pr create`) name no branch: the dirty main is checked. Off Windows, holders `wt` and `WT` are two trees. `--head`, `-H`, `--head=`, `--head OWNER:B`, `gh pr ready B` and a REST `head=` (with and without `OWNER:`) are each checked in the worktree holding the branch, not in the call's dirty directory. The reverse also holds: a dirty holder refuses, and a plain call from the clean main passes. A branch none holds is refused. So are an unpushed holder, a second holder that is dirty and a stale (prunable) holder. The refusal's Checked lines name exactly the trees checked, the clean ones marked clean. |
| R12 trap | `BranchHolderWithAnUnparsableDydoJson_IsRefused` | 1 | DYD-1743: a clean, pushed holder whose `dydo.json` does not parse is refused, and is not marked clean. |
| R13 | `ForeignRepository_IsRefused` | 12 | Same host, owner and name pass, however the case, `.git`, scheme, scp form or host prefix is written. Another owner, name or host is refused, with "that repo's checkout". An scp origin matches a bare `OWNER/REPO`. A GHE origin does not match a bare `OWNER/REPO` (github.com by default), and does match its own host. |
| R14 | `RepositoryGhPicks_DecidesTheForeignRefusal` | 33 | The PR URL beats `-R`. The last `-R`/`--repo` wins, at gh's and at the verb's level. `-R` beats an inline `GH_REPO`, the inline one beats the inherited one, and the inherited one decides alone. `env -u`, `--unset NAME`, `--unset=NAME`, `env -i` and an empty `GH_REPO=` apply left to right, in both orders. For `gh api`: `--hostname`, the URL's host, `api.github.com` as github.com, and a lone `{owner}` or `{repo}` from `GH_REPO` or else the origin. |
| R15 | `OutsideGit_APrCallIsAllowed` | 7 | Outside git: a plain call, one naming another repository, a `bash -c` wrapper, an `-EncodedCommand` and a Codex argv wrapper all pass, in Bash, the worker lane and Codex. |
| R16 | `Refusal_RepeatsOnEveryTry_AndLeavesTheReviewWarnUntouched` | 8 | A dirty tree, and an inherited foreign `GH_REPO`, each refuse `gh pr create --fill` without the review-block text, in Bash and the worker lane. Unarmed: three refusals (an odd count), then the ready tree's call meets the warn and passes on its retry. Armed: a warned first try, one refusal, then the identical retry passes at once (DYD-386). |

**Total:** 121 rows in 8 methods (111 before round 1, the count the hostile runs below used), each method with one `Job` tag. A class run takes 15 to 19 s (the
`Duration` dotnet test reports) on this machine.

**Expected values.** Each comes from the spec's words: the problem kinds (staged, unstaged,
untracked, no upstream, upstream), "project root", "clean", "dydo pr-ready" and "that repo's
checkout". The tree paths come from the fixture. Two assertions name text the code prints and the
spec only implies: `branch nope` for a missing branch, and "review block" for the review-block
nudge's message, which `GuardHookNudgeTests` already pins.

## Traps ported and dropped

The trap pass read `GuardPrReadyTests.cs` at `1fed74fae` in full, and grepped the other seven wiped
files for the tree, cwd and repository checks.

**Ported as boundary rows.** A bug (DYD-386, DYD-391, DYD-1743) is named as `trap:` in its
method's Job. DYD-374 is the check's Feature: its rows are spec coverage, not a trap.

- **DYD-374:** the five tree states (R10), now with "behind" and a no-fetch row.
- **DYD-386:** a refused call neither arms nor spends the warn (R16).
- **DYD-391:**
  - the call-directory forms, including the blank `cwd`, tool `cwd` and `workdir` (R11);
  - the named-branch forms and the prunable, unpushed and second holder (R12);
  - the inherited `GH_REPO` table and the foreign rows with and without a worktree (R13, R14).
- **DYD-1743:** the malformed-config holder (its own method).
- From the old clean-tree table: the `{owner}`/`{repo}` placeholder rows, the GHE URL and
  `--hostname` rows, and the PR-URL rows.

**Dropped:**

- **The PowerShell backtick continuation before `--head`.** It is R02, L1's.
- **Everything about reading the call:** every PR-call-form table row (chains, prefixes,
  substitutions, heredocs, wrappers, failed readings, `-EncodedCommand` inside git, Codex argv
  envelopes). That is L1's, R01-R09. L2 uses plain `gh pr ready`, `gh pr create … --body '##
  Independent review'` and `gh api` POSTs, so that no review-block warn mixes into a row.
- **Every body-file row** (`BodyFileCalls`, the bytes, links and cap rows, the placeholder operand,
  the `dydo.json` copies of the nudge). They are L4's, R22-R29.
- **The `cli` (`--command`) lane rows.** That lane is DYD-3321's.

## Plants

The driver and plant list are kept out of the repo, in `/var/tmp/dyd3487-plants/`. For each plant
it applies one exact source edit, runs the class through `run_tests.py` under the 8G cap, records
the red rows, and restores the bytes. The worktree was clean after every pass.

All 46 plants turned red, each on the row whose job names its bug. I read each log for the failing
row and its message, not a build error. Two rounds of plants first failed to build: the analyzers
(IDE0051, IDE0060, CS0161, CS8518, S3358) turned an orphaned member or a reworded line into a build
error. Those plants were rewritten to keep every member referenced and rerun (P13, P14, P16, P21,
P37).

The first round also showed one gap: P30, "the first pr-level `--repo` wins", stayed green. The two
R14 rows with two verb-level repo flags were added for it, and P30 now turns red.

| # | Bug planted | Red rows | Methods red |
|---|---|---|---|
| P01 | untracked files not counted | 24 | R10, R11, R12, R16 |
| P02 | staged changes not counted | 2 | R10 |
| P03 | unstaged changes not counted | 2 | R10 |
| P04 | no upstream passes | 2 | R10 |
| P05 | behind the upstream passes | 2 | R10 |
| P06 | ahead of the upstream passes | 3 | R10, R12 |
| P07 | the check fetches before comparing | 2 | R10 (remote moved, both lanes) |
| P08 | the worker lane skips the PR-ready check | 8 | R10, R16 (worker rows) |
| P09 | a Codex argv call skips the check | 2 | R10 (envelope and argv) |
| P10 | the tool input's cwd and workdir are ignored | 8 | R11 |
| P11 | the workdir beats the tool input's cwd | 2 | R11 |
| P12 | a relative per-call directory resolves under the process directory | 2 | R11 |
| P13 | no cwd falls back to the process directory | 3 | R11 |
| P14 | the refusal does not say "project root" | 3 | R11 |
| P15 | a whitespace cwd counts as a directory | 2 | R11 |
| P16 | the refusal names no tree | 36 | R10, R11, R12, trap, R16 |
| P17 | a named branch is checked in the call's directory | 17 | R12, trap |
| P18 | only the first holder is checked | 1 | R12 |
| P19 | a branch no worktree holds passes | 2 | R12 |
| P20 | a stale holder passes | 1 | R12 |
| P21 | a clean tree is not marked clean | 2 | R12 |
| P22 | `OWNER:` stays in the branch name | 2 | R12 |
| P23 | the host is not compared | 4 | R13, R14 |
| P24 | case is compared | 18 | R12, R13, R14 |
| P25 | `.git` is compared | 19 | R12, R13, R14 |
| P26 | a name with no host is not github.com | 12 | R12, R13, R14 |
| P27 | the foreign refusal does not say "that repo's checkout" | 18 | R13, R14, R16 |
| P28 | a `gh pr ready` PR URL does not decide | 2 | R14 |
| P29 | gh's `-R` beats the verb's `--repo` | 3 | R14 |
| P30 | the first verb-level `--repo` wins | 2 | R14 |
| P31 | an inline `GH_REPO`, set or emptied, is ignored | 8 | R14 |
| P32 | the inherited `GH_REPO` is ignored | 4 | R14, R16 |
| P33 | `env -i` keeps `GH_REPO` | 1 | R14 |
| P34 | `env -u`/`--unset NAME` keeps `GH_REPO` | 3 | R14 |
| P35 | `env --unset=NAME` keeps `GH_REPO` | 1 | R14 |
| P36 | `GH_REPO` changes apply right to left | 3 | R14 |
| P37 | `gh api --hostname` is ignored | 1 | R14 |
| P38 | a `gh api` URL's host is ignored | 1 | R14 |
| P39 | `api.github.com` is not github.com | 1 | R14 |
| P40 | a lone placeholder takes nothing from the origin | 2 | R14 |
| P41 | a lone placeholder takes nothing from `GH_REPO` | 1 | R14 |
| P42 | a directory outside git is checked as a tree | 5 | R15 |
| P43 | the tree refusal does not ask for `dydo pr-ready` | 36 | R10, R11, R12, trap, R16 |
| P44 | the tree refusal does not name what failed | 17 | R10, R16 |
| P45 | the PR-ready check runs after the warns | 4 | R16 |
| P46 | DYD-1743: a malformed `dydo.json` throws out of the tree check | 1 | trap |

**Every code path.** A PR call reaches the tree check through `HandleBashCommand`, from the
top-level lane and from the worker lane (`isWorker`), and through the scanner's text path or its
argv path. P08 and P09 cut each of those, and rows in every lane go red. Past `CheckPrReady`, the
tree, repository and refusal code is one path for every lane, so R11-R14 run in the Bash lane only.

**Plants P42 left green.** These are the two R15 rows with a plain `gh pr ready 12`. Once git cannot
open the directory, the plant leaves its problem list empty, and the call passes as it should. The
wrapped and foreign rows go red.

**No plant targets** PowerShell's reading of the line (L1's). Before round 1, none targeted the
case-insensitive de-duplication of tree paths either; round 1's comparer plant does.

## Review round 1 (DYD-3501)

Blockers 1-4 were L2's. Each new row was green before its plant and red under it, on the row named:

| Plant (product, then restored) | Red |
|---|---|
| `TreePaths` ignores case off Windows | the `wt`/`WT` row only |

Round 2 (DYD-3510): the `wt`/`WT` row runs on every platform. Where the scratch filesystem aliases
`WT` to `wt` (Windows, default macOS), the second holder is `wt2`, with matching expectations.
| an argument after `-H`/`--head` anywhere is the head | `--title -H topic`, `--body --head topic` |
| gh's flags before `pr` are the verb's | both pre-verb rows, and two `-R` order rows |
| a lone `{repo}` ignores the inherited `GH_REPO` | `GH_REPO=acme/other` row only; `other/lc` stays green |
| a hard block deletes every armed warn marker | the four armed R16 rows only |
| a hard block toggles the review-block marker | all eight R16 rows; four tries would have hidden it |

## Hermeticity

Each input the PR-ready check reads, and how the class controls it:

| Input | Control |
|---|---|
| `GH_REPO` | The base clears it. R14 and R16 rows set it, and the base restores it at dispose. |
| Every `GIT_*` | The base clears them. The outside-git rows set `GIT_CEILING_DIRECTORIES` to the temp root and restore it in a `finally`. |
| A checkout above the project | Every in-git row has its own checkout in its project, which git finds first. The outside-git rows stop git at the project. |
| `HOME`, `XDG_CONFIG_HOME` (git config) | Scratch `HOME`; `XDG_CONFIG_HOME` cleared. `PushedRepository` sets the identity and signing. |
| Network and fetch | Origin's fetch URL names GitHub but nothing fetches. The no-fetch row's fetch URL is the local bare remote. |
| The process directory | `nested` in R11, restored by the base. Every other row runs in the project. |

**Hostile runs.** These ran on `a7c554040`, with the hostile values reaching the test host through
`.runsettings` (as in DYD-1734):

| Run | Environment | Result |
|---|---|---|
| Rb | `TMPDIR` inside a git checkout with one commit | 111 passed |
| Rd | `GH_REPO=hostile-owner/elsewhere`; `GIT_DIR` and `GIT_WORK_TREE` naming a foreign checkout; `HOME` and `XDG_CONFIG_HOME` with `init.defaultBranch`, `commit.gpgsign=true` and a `core.hooksPath` whose hooks fail and leave a marker | 111 passed; no hook marker. The only write was Reqnroll's `xdg/Reqnroll/userid`, as in DYD-1734 |

The ceiling was also planted once under Rb: without it, all 7 outside-git rows go red. So the hostile
`TMPDIR` reached the test host, and the ceiling is what holds those rows.

## Notes for L7 and the area

- **`ci.yml`.** L7 added `GuardRoutesPrTreeTests` to `GUARD_CLASSES`; it passes on
  `guard-windows`. Its one platform-aware fixture is round 1's case pair, which checks the filesystem.
- **Shared bases.** No change needed. `PushedRepository` is reused unchanged.
  `PushedProjectTemplates` is not used (gap G6). A row builds its checkout in about 10 git
  processes; the area index has the Windows cost.
- **Spec reading 1, the refusal.** The spec ends the PR-ready paragraph with "The refusal names
  what failed and asks for `dydo pr-ready` there". The code asks for it only in the tree refusal.
  The foreign-repository refusal says to run the call from that repo's checkout, and the wrapper
  refusal says to run gh directly. The rows read the sentence as the tree refusal's. If it means
  every refusal, the foreign and wrapper refusals miss it.
- **Spec reading 2, gate evidence.** `PrReadyCheck.TreeProblems` also refuses committed or staged
  gate evidence under the changelog. The enforcement spec's tree states do not list it, and no L2
  row covers it. It may belong to the `dydo pr-ready` spec (L3).
- **Findings.** No plant exposed a product bug, so no Bug ticket was filed.

## Refusals

The hook refused three commands for their form only:

- **A chained `cd`, twice.** Each time I took the prescribed literal-path route once, and the rerun
  read the same files.
- **A command with variable expansions.** I split it into literal-path commands, and the rerun ran
  the same hostile runs.

It also refused a Python program on stdin, a separate anchor check before the plant run. I did not
retry or repackage it, because the driver checks each anchor itself before it edits.
