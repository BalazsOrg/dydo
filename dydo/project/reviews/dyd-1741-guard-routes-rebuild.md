---
area: project
type: reference
---

# DYD-3320 - The guard-routes tests, rebuilt from the spec

[DYD-3320](https://linear.app/bodnar-balazs/issue/DYD-3320) is the guard-routes area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741). It follows the method in
[dyd-1734-guard-hook-rebuild.md](./dyd-1734-guard-hook-rebuild.md). Base:
`origin/feature/dydo-4-0-0` at `1fed74fae4e88e71b75a770fd020bef1c18ebf9c`. The trap pass reads the
old tests from that commit.

This is the area's index. L0 wiped the old tests and wrote the behaviour list; each leaf wrote its
own record with its rows, traps ported and dropped, and plants; L7 joined them (DYD-3492).

## Leaves

| Leaf | Scope | Old files read for traps | Record | Classes in `Integration/GuardRoutes/` |
|---|---|---|---|---|
| L1 | PR-ready check: which calls count | `GuardPrReadyTests` | [l1](./dyd-1741-guard-routes-rebuild-l1.md) | `GuardPrCallCountTests` |
| L2 | PR-ready check: the tree, the repository and the refusal | `GuardPrReadyTests` | [l2](./dyd-1741-guard-routes-rebuild-l2.md) | `GuardRoutesPrTreeTests` |
| L3 | The `dydo pr-ready` command | `PrReadyCommandTests`, `GuardPrReadyTests` | [l3](./dyd-1741-guard-routes-rebuild-l3.md) | `GuardRoutesPrReadyTreeTests`, `GuardRoutesPrReadyBodyTests` |
| L4 | The review-block nudge's body file | `GuardPrReadyTests` | [l4](./dyd-1741-guard-routes-rebuild-l4.md) | `GuardRoutesBodyFileTests` |
| L5 | The merge routes | `GuardMergeRouteTests` | [l5](./dyd-1741-guard-routes-rebuild-l5.md) | `GuardRoutesMergeTests` |
| L6 | Worker lane, mode-set reminder, raw worktree removal | `GuardWorkerLaneTests`, `GuardWorkerLaneMergeTests`, `WorkerLaneClassificationTests`, `GuardModeSetTests`, `GuardWorktreeRemovalTests` | [l6](./dyd-1741-guard-routes-rebuild-l6.md) | `GuardRoutesWorkerLaneTests`, `GuardRoutesModeSetTests`, `GuardRoutesWorktreeRemovalTests` |
| L7 | Join: merges, `GUARD_CLASSES`, live references, this index, the area PR | none | this file | none |

A leaf reads every old file for traps in its own scope, not only the ones listed. Every case
drives `dydo guard` as a hook call (`Bash`, `PowerShell`, a Codex shell tool or argv array), or
`dydo pr-ready` as an agent runs it. None uses the guard's CLI `--command` lane, which DYD-3321
owns. Every row whose answer git decides gets its own checkout, with a local bare remote.

## Spec sources

- `dydo/understand/guard-system-enforcement.md` (Also Enforced), cited as **enf**.
- `dydo/understand/guard-system-nudges.md` (the mode-set reminder; the review-block nudge's body
  file), cited as **nudges**.
- `dydo/reference/dydo-commands-delivery.md` (`dydo pr-ready`), cited as **delivery**.
- `dydo/understand/guard-system-hook.md` (the worker lane), cited as **hook**. Not named on the
  ticket; the worker lane's spec lives there (gap G3).
- `dydo/understand/guard-system-bash.md` §1, the raw worktree removal clause, cited as **bash 1**.
- `dydo/guides/working-tree-standard.md`; DR 045 §3, DR 061 decisions 6-8, DR 065.

## Behaviour list

### L1 - PR-ready check: which calls count

| # | Behaviour | Source |
|---|---|---|
| R01 | The PR-opening calls are `gh pr create`, `gh pr new`, `gh pr ready`, a `gh api` POST to `repos/OWNER/REPO/pulls`, and `gh api graphql` naming `createPullRequest` or `markPullRequestReadyForReview`. A REST PATCH of `draft` is not one. | enf |
| R02 | The line is read as its shell reads it: PowerShell for the PowerShell tool and Codex on Windows, bash for Claude's Bash, both when unknown, and also as PowerShell when a bash line uses PowerShell syntax (backtick continuation, `&` starting a line, `$env:`). A reading that loses a `--head` another reading names adds no call. | enf |
| R03 | A call counts at command position: after `;`, `&&`, `\|\|`, `\|`, a line break, a group or a subshell; past `VAR=value`, shell keywords and the listed prefixes (`env` to `wsl`); gh under any path, case or `.exe`; `-R`/`--repo` before `pr`. | enf |
| R04 | A commit message, `grep` pattern, comment or heredoc body quoting a call does not count. A `$(...)`, or a bash backtick substitution, runs its command wherever its shell expands it, inside double quotes too, not single. | enf |
| R05 | A wrapper whose command string makes a call is refused unread, asking to run gh directly: `pwsh`/`powershell -Command`, `bash`/`sh`/`zsh`/`dash`/`ksh -c`, `cmd /c` or `/k`, `eval`, `iex`/`Invoke-Expression`, `env -S`/`--split-string`, `ssh`, `watch`. So is any `-EncodedCommand`. | enf |
| R06 | A line the check cannot finish reading is refused when it holds a partial PR call, or a nested part and the word `gh`, `pwsh` or `powershell` (any path, case, `.exe`). Without one, it makes no PR call. | enf |
| R07 | Aliases, functions and other programs are not followed. | enf |
| R08 | A Codex shell envelope (`[bash\|sh\|zsh, -c\|-lc, script]`, `[pwsh\|powershell, options, -Command, script]`) is its script. Any other array is refused when its program is a wrapper holding a call or any of its words reads as one (admiral ruling 2026-10-27). | enf |
| R09 | `--help` or `-h` as a flag of its own on `create`, `new` or `ready` is no PR. As a flag's value, after `--`, or with a real call later in the line, it still counts. | enf |

### L2 - PR-ready check: the tree, the repository and the refusal

| # | Behaviour | Source |
|---|---|---|
| R10 | A PR call is refused while its tree has staged, unstaged or untracked files, or HEAD has no upstream or differs from it. The upstream is the local remote-tracking ref; nothing is fetched. | enf |
| R11 | The tree is the call's directory: the tool input's `cwd`, else Codex's `workdir` (a relative one under the payload's `cwd`), else the payload's `cwd`, else the project root. The refusal says which. | enf |
| R12 | A call naming its branch (`--head [OWNER:]BRANCH`, `gh pr ready BRANCH`, a REST `head`) is checked in every worktree with that branch checked out instead. It is refused when none has it, or when git lists one it cannot open (stale, prunable). The refusal names every tree checked, the clean ones marked clean. | enf |
| R13 | A call on a repository other than the tree's `origin`, by host, owner and name (case and `.git` aside; github.com when none is named), is refused: run it from that repo's checkout. | enf |
| R14 | The repository is the one gh picks: a `gh pr ready` PR URL, else the last `-R`/`--repo`, else an inline `GH_REPO`, else an inherited one, with `env -u`/`--unset`, `env -i` and an empty `GH_REPO=` applied left to right. For `gh api`, the endpoint's host (URL host or `--hostname`); a lone `{owner}` or `{repo}` takes its part from `GH_REPO` or the origin. | enf |
| R15 | A directory outside git is allowed, wrapped call or not. | enf |
| R16 | The refusal names what failed and asks for `dydo pr-ready` there. It is a hard block: refused on every try, and it neither arms nor spends a warn on the same call (DYD-386). | enf, nudges |

### L3 - The `dydo pr-ready` command

| # | Behaviour | Source |
|---|---|---|
| R17 | It checks the current directory's tree, or the tree at `<path>`, by R10's rules. A body file in `dydo/agents/workspace/` is ignored, so it is no untracked file. | delivery |
| R18 | A path outside a git work tree is a problem; so is a `dydo.json` the warning scan cannot parse. | delivery |
| R19 | Each problem prints one `not ready:` line on stderr and the exit is 1. When all hold it prints one `ready:` line and exits 0. | delivery |
| R20 | `--body`: the body names a ticket key and holds a `## Independent review` section with a parsable PASS block, fenced or not. Rubric `code`, `docs` or `merge`; candidate of 7-40 hex digits, may be backticked; fields after semicolons; `candidate:` and `base:` accepted independently; hyphen, en or em dash. Prose-only PASS lines and a missing or invalid candidate are refused with the expected form. Base is optional; a parsed base uses the same SHA form. Grammar only: no SHA is resolved, matched to HEAD or checked for ancestry. Carried in: the `pr-ready` half of `review-pass-grammar.feature` (merge rebuild). | delivery |
| R21 | `--base <ref>` selects the target for `explains:` warnings, default local `origin/HEAD`, nothing fetched; warnings never affect readiness. `ExplainsTests` (docs rebuild) already pins the default, the explicit base and the merge base; L3 adds only what it misses. | delivery |

### L4 - The review-block nudge's body file

DYD-1734 keeps `GuardHookNudgeTests.ReviewBlock_WarnsAPullRequestWithoutAnIndependentReview`
(inline body and a plain reviewed file). L4 covers the rest and does not repeat it.

| # | Behaviour | Source |
|---|---|---|
| R22 | The nudge fires on `gh pr create`, not `gh pr new`; behind leading assignments and a bare `env` with `-i`, `-u`/`--unset`, `-C`/`--chdir`, `--`. Other prefixes slip past. | nudges |
| R23 | A `--body-file`/`-F` file is read as that call's body and clears only the call naming it. | nudges |
| R24 | The operand is plain: bare or wholly inside one pair of quotes, from the allowed characters. PowerShell also admits `\` and a drive; in bash a backslash keeps the warning. Every reading gives the same operand between plain blanks. No `.`, `..` or empty name, no trailing separator, no link through one. | nudges |
| R25 | Read only for a lone call: any joined command, subshell, group, comment, leading assignment, `env` prefix, redirection, heredoc or here-string means it is not read. `dydo pr-ready --body f && gh pr create … -F f` warns. | nudges |
| R26 | No word in the line may expand, by the bash and PowerShell lists in the spec. | nudges |
| R27 | The file must be a regular file inside the call directory's work tree after links resolve (git decides, `GIT_DIR`/`GIT_WORK_TREE` ignored), not off-limits, at most 256 KiB and valid UTF-8. The guard only reads it. | nudges |
| R28 | Any other body file keeps the warning, with no error: missing, a directory, `-`, an expansion, outside the tree or linked out, over size, outside git. | nudges |
| R29 | A `dydo.json` copy holding the older pattern is read with the current one; with both copies, the stricter stays. | nudges |

### L5 - The merge routes

| # | Behaviour | Source |
|---|---|---|
| R30 | `gh pr merge` is refused into any base, with `--auto`, `-R`/`--repo` before `pr`, gh under any path, case or `.exe`. | enf, DR 061 §7 |
| R31 | `gh api` on `pulls/N/merge`, `pulls/N/merge-async` or `merges`, path or URL, any method. | enf |
| R32 | `gh api graphql` naming `mergePullRequest`, `enablePullRequestAutoMerge` or `mergeBranch`. | enf |
| R33 | A default-branch change: `gh repo edit --default-branch`; a `gh api` PATCH of `repos/OWNER/REPO` with `default_branch`. | enf |
| R34 | A `git push` updating `master`, `main` (any case) or the branch `origin/HEAD` names: each refspec's destination (`dst`, else `src`; `+` and `refs/heads/` dropped); `HEAD`/`@` as the current branch; a matching glob; `--all`, `--branches`, `--mirror`; no refspec goes to the upstream, else the current branch. | enf |
| R35 | Git state is read offline, in the call's directory or the one `git -C` names. Unreadable state never blocks on its own; a named default destination blocks everywhere. | enf |
| R36 | The line is read as the PR-ready check reads it. These pass: `gh pr view`, `gh pr merge --help`, a quoting commit message, heredoc body or `grep` pattern, `git push origin feature/x`, `git push -u origin DYD-1-x`, a `gh api` GET of a PR, `dydo merge` in the worker lane, a conflicted merge's local push to its feature branch. | enf |
| R37 | A wrapper's command string is read and refused for the route it holds. A Codex bare argv array: gh or git as its program, or a wrapper holding a route, is refused; another program's arguments are data (`["grep","-rn","gh pr merge","."]` passes). | enf |
| R38 | Every refusal names `dydo merge`; the push and default-branch refusals also say the default branch is the user's. Every caller, top-level or sub-agent, under Bash, PowerShell and Codex argv. | enf, DR 061 §7-8 |
| R39 | The blocks run with the hard blocks, after the dangerous patterns, before every nudge; a refusal never arms a warn. | enf |
| R40 | Carried in, **B60 both halves** (guard-shell L4 cut its row to this file): in PowerShell a backtick before CRLF inside a word ends the statement, so ``x`\r\ngh pr merge 5`` and ``x`\r\ngit push origin main`` are refused; between words or after a quoted argument it continues the line, so ``echo x `\r\ngit push origin main``, ``echo 'x'`\r\ngh pr merge 5`` and ``echo "x"`\r\ngh pr merge 5`` pass (DYD-665). L5's record must say both halves are kept. | guard-shell B60 |

Accepted residuals, one record line each and no row: an `-EncodedCommand` or nesting past eight
wrappers; a GraphQL query or body read from a file or stdin; aliases, functions and scripts; a push
destination only git config sets.

### L6 - Worker lane, mode-set reminder, raw worktree removal

DYD-1734 keeps `GuardHookCallerTests` (four allowed, three refused, the every-token rows). L6
covers the rest and does not repeat them.

| # | Behaviour | Source |
|---|---|---|
| R41 | A call carrying `agent_id` is a sub-agent; a T3 `delegate_task` child sends none and is read as top-level (DYD-1072). | hook |
| R42 | Each command on the allowed list passes in the lane: `check`, `fix`, `gap-check`, `test` (with `gate` and `dashboard`, DYD-3245), `graph`, `validate`, `mode`, `archive`, `clean`, `pr-ready`, `token-limit` (DYD-342), `merge`, `survey`, `statechart` (first word only, so `install-skill` and `resume` pass), `help`, `version`, `-h`/`--help`/`--version`. Each top-level command is refused: `init`, `adopt`, `index`, `guard`, `map`, `completions`, `_complete`. | hook |
| R43 | Every registered command sits on exactly one list; a registry test fails on a command on neither; the refusal prints both lists. | hook |
| R44 | A line the 3.3.0 pattern does not match is allowed as in 3.3.0. The lane holds under Bash, PowerShell and Codex shell tools. `dydo merge` in the lane passes the merge-route check. | hook, enf |
| R45 | An executing `dydo mode set` is warned on every host and direct guard invocation: the first try stops, the same command's retry passes. The key is the full command, whitespace runs normalized; the opposite transition and other commands get their own warning. | nudges |
| R46 | Only an executing mode set meets it: quoted, pathed and indirect forms and mentions as the spec reads them (cut from `machine-mode.feature`). | nudges |
| R47 | Hard blocks run first and leave warning markers intact. Carried in: `GuardWarnOrderTests.ModeSet_WithAHardBlock_NeitherArmsNorSpendsAnyWarn`, with `permission_mode` (DYD-1734). | nudges |
| R48 | Carried in (modes rebuild): a sub-agent's mode set meets the same reminder and retry. | nudges, hook |
| R49 | Every `git worktree remove` form is refused on every try: plain, `-f`, `-ff`, `--force`, after a quoted `git -C "C:\My Repo"`. So is a recursive delete (`rm -r`, `Remove-Item -Recurse`, `rd /s`) of a worktree: a `worktrees` folder or one entry in it (two deep under `.t3/worktrees/<project>/<thread>`), bare or quoted, a quoted name with spaces. Feature: DYD-362. | bash 1 |
| R50 | Deleting inside a tree (its `bin`, `obj`) stays allowed; `dydo clean` and `dydo archive` pass, in the worker lane too. Carried in: `PathUtilsTests` "worktree root" (docs rebuild). | bash 1, hook |

## Gaps

- **G1 Landing.** `dydo merge` merges only into `feature/*`. Each leaf pushed a branch cut from
  `6e416394` with no PR; L7 merged them into `dyd-3320-guard-routes` with merge commits and opened
  the one area PR.
- **G2 Body file.** Guard-shell cut the review-block nudge's body file to DYD-3320; L4 owns it.
- **G3 Worker lane spec.** It lives in `guard-system-hook.md`, which the ticket does not name.
- **G4 Archive overlap.** `ArchiveGuardTests` (B42, archive rebuild) pins the `git worktree remove`
  forms; L6 covers only what it leaves.
- **G5 Live references.** Done by L7: `dydo/guides/adding-a-command.md` names
  `GuardRoutesWorkerLaneTests`; verify-dydo's `machine-mode.md` names `GuardRoutesModeSetTests`
  and `worker-lane.md` names `GuardRoutesWorkerLaneTests`.
- **G6 Fixture.** No class used `PushedProjectTemplates` (it allocates outside `FixtureRoot`); L7
  removed it.
- **G7 One-way.** The area PR edits `GUARD_CLASSES` in `.github/workflows/ci.yml`, so Balázs merges
  it himself.

## The join

- **Merges.** The six leaves merged without conflict. Merging `feature/dydo-4-0-0` at `794b50e81`
  conflicted on `WorkerLaneClassificationTests.cs`, wiped here and edited by DYD-3245, which added
  `test` to the worker lane's allowed list. The wipe stands; `GuardRoutesWorkerLaneTests` took the
  change: `test` on its copy of the spec's list, and two allowed rows, `dydo test gate` and
  `dydo test dashboard`.
- **DYD-342 join.** Merging this area at `9187084b9` into the token-limit gate deleted two files
  that DYD-342 had edited. The deletions stand. `WorkerLaneClassificationTests.cs` had added
  `token-limit` to the allowed list. `GuardRoutesWorkerLaneTests` now carries `token-limit` on its
  copy of the spec's list, plus one allowed row, `dydo token-limit --base origin/main`.
  `PrReadyCommandTests.cs` had only added a merge target to its fixture. `GuardRoutesPrReadyCase`
  now gives its tree and each clone the same `origin/HEAD` target, because without one the gate
  reports pr-ready as not ready. The gate's own `dydo pr-ready` rows live in `TokenLimitGateTests`.
- **`SHELL`.** Off Windows the guard reads `SHELL` for the shell a Codex call runs in. L4 and L6
  pinned it in their own case bases; L2, L3 and L5 sent Codex rows without it. `HostIsolation` now
  pins it to bash off Windows, and the two case-base pins are gone. Setup and the process tests set
  their own `SHELL` after `HostIsolation`'s, as before; L1 still picks one per lane.
- **L5's class** moved from `Integration/GuardHook/` to `Integration/GuardRoutes/`.
- **R22 overlap, kept.** `Setup/DefaultNudgeTrapTests` pins four prefixed `gh pr create` forms
  against the pattern a fresh `dydo init` ships (setup area, DYD-736 trap). L4's R22 rows pin the
  nudge's reading at the guard in every lane. Different subjects, so both stay.
- **Windows.** All nine classes are in `GUARD_CLASSES`. The first `guard-windows` run, on
  `9a8ab0f45`, failed 155 L5 rows, all in teardown: git's read-only objects in L5's bare origin
  under `HostIsolation`'s scratch folder broke `Directory.Delete`. `HostIsolation` and L2's stale
  worktree row now use `LinkSafeDelete.DeleteTree`. The job also hit its 20-minute limit mid-run.
  L5 took 5.3 min there against 29 s on Linux (about 11x), so the area needs about 30 min on Windows,
  plus about 8 for the classes already listed. `timeout-minutes` rose to 60; no class left the list.

## Out of area

| Behaviour | Where it is tested |
|---|---|
| Plan-mode block, Agent-tool notice | DYD-1734, `GuardHookAnswerTests` |
| Archive-before-delete branch and push rules | DYD-3322, `ArchiveGuardTests` |
| The guard's `--command` lane on these routes | DYD-3321 |
| `dydo merge` itself | DYD-3327, merge rebuild |

Traps ported and dropped, plants and hostile runs are in each leaf's record.

## Counts and times

| | Methods | Rows | Plants |
|---|---|---|---|
| Old area at `1fed74fae` | 89 in 8 files | about 872 (DYD-1520's count) | none |
| L1 | 10 | 174 | 96, all red |
| L2, with review round 1's ten rows | 8 | 121 | 52, all red |
| L3 | 20 | 60 | 44, all red |
| L4 | 9 | 443 | 57: 52 red, 5 unreachable at the boundary |
| L5 | 20 | 160 | 49, all red |
| L6, with the join's two `dydo test` rows | 18 | 221 | 32, all red |
| New area | 85 in 9 classes | 1179 | 330 |

Through `run_tests.py` under the 8G cap, after review rounds 1-2 (DYD-3501, DYD-3510; L2's record
holds the plants) and the `8085bb79` merge: the area 1179 passed, 0 failed, 3 m 37 s; the full suite
5098 passed, 39 skipped (none here), 0 failed, 10 m 15 s. The old area's time is not measured: an exception to DYD-3320 item 6.
