---
area: project
type: reference
---

# DYD-1741 - The `dydo merge` tests, rebuilt from the spec

[DYD-3327](https://linear.app/bodnar-balazs/issue/DYD-3327), one area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), on base `51d4bdaa8`. It follows the method in
[the guard-hook rebuild](./dyd-1734-guard-hook-rebuild.md). The author wrote this record; it claims no
independent review. The wipe is `29a6af33c`. The trap pass read the old files at `51d4bdaa8`.

## The behaviour list

Spec: `dydo/reference/dydo-commands-delivery.md` (`dydo merge`), DR 061, DR 058, DR 065,
`dydo/guides/working-tree-standard.md` (Merging), and
`dydo/reference/working-specs/dydo-3-6-0/safe-feature-merging.md` at `51d4bdaa8`. Every case drives `dydo merge` as an
officer meets it. `MergeCommandLineTests` parses the real command line. The rest call
`PullRequestMerge.Run`, the command's action, with the values the parser passes, so a pause before a reread
is recorded, not slept. The answer comes from the exit code, stdout, stderr and what was written to the fake
GitHub, or where the target ref ended. Each method carries one `Job` trait.

| Behaviour the spec promises | Class |
|---|---|
| Both pins are full 40-character hex SHAs, checked before any call, head first; `--dry-run` writes nothing | `MergeCommandLineTests` |
| The repository is the one origin names (HTTPS, scp, `ssh://`, ports, credentials, `insteadOf`); refusals for no origin, no project, a nested repository and a top level that is not the `dydo.json` folder; an SSH alias host and an unreachable GitHub are tool errors; `GIT_*`, `GH_REPO` and `GH_HOST` change nothing; the PR is in that repository | `MergeRepositoryTests` |
| A closed PR first (already integrated whatever the pin, else refused); draft and fork refused; Base (feature pattern, git's branch-name rule, default branch read fresh in any case, `origin/HEAD`, master/main, unreadable default); Head; the tip from the ref equals the pin, dry run or real | `MergeTargetTests` |
| The Independent review section and its bounds, the PASS line grammar, abbreviations GitHub resolves, the rubric, a FAIL for the SHA, the reviewed base, the no-base note for a missing or unparsed base (`; base nope`), the `found PASS` lines; a real merge without a usable PASS writes nothing | `MergeReviewTests` |
| Suites, runs and statuses to the last page; green conclusions; required checks from protection and rulesets; the `blacksmith-sh` exception in every form; ignored suites named on a merge and a dry run; unreadable checks are tool errors; a real merge whose checks are not green writes nothing | `MergeChecksTests` |
| `POST /merges` with the validated base and SHA after a re-read of the ref; the commit message and trailers; 409, 404, 204, 403 and 422; the first-parent check; the receipt; `yes`, `pending` after about four seconds, or `unverified`, never `no`; the default-branch warning; a safe rerun | `MergeLandingTests` |
| The two-parent commit and the unforced `updateRefs` from the pin; a base that moved, a base that is gone, a failed move, a lost answer; every write on the pin; the receipt's rereads after the hand-built merge | `MergeTwoParentTests` |

`MergeScenario`, `FakeGitHub` and `TargetBranch` stay as fixtures. The scenario now allocates under
`FixtureRoot` and swaps the homes through `HostIsolation`.

**Spec promises with no code behind them.** The working-tree standard (Merging, second rule) and DR 065 §11
say `dydo merge` accepts a PASS on an ancestor reached by clean syncs, needs a green DYTEST receipt keyed by
the combined tree, and refuses a hand-shaped merge. None of these is built: the command reads only a PASS on
the head and has no receipt or merge-tree check. The command contract
(`dydo-commands-delivery.md`) promises none of them. No case was written for them.
[DYD-3336](https://linear.app/bodnar-balazs/issue/DYD-3336) owns them.

## Traps

Ported as boundary cases, each tagged `trap:`:
- **DYD-523:** a stale `base.sha` with the pin on the ref lands on the ref; a pin off the ref is refused,
  dry run or real; the ref is re-read before the POST.
- **DYD-523 r1:** a base moved into the SHA's history fails the two-parent move.
- **DYD-535:** the receipt never says `no` after a successful write. Its rows cover delayed, persistently
  false and failed rereads on the hand-built two-parent path, where it was found, and on the POST path.
  Rereads that run out take about four seconds.
- **DYD-618, DYD-624:** colon fields, and a base field that names no SHA (`; base nope`), merged with the
  skipped-base note. The pr-ready half of the shared-grammar scenario goes to guard-routes.
- **DYD-1105:** the inert app's ignored suite is named on a dry run and on a real merge.
- **DYD-1121:** `dytest-ci-balazsorg`'s queued empty suite is not exempt.
- **LC on a free plan:** the rulesets read answers `403 Upgrade to GitHub`, and nothing is required.

Dropped, since they test what never happens in practice:
- a merge commit GitHub names as all zeros, `3333` or nothing;
- a repository with no `node_id`;
- the `OriginRepository.Parse` and `FeatureBranch.IsValid` unit rows, which the boundary rows replace
  (P07-P10, P30-P33 show the boundary goes red for the same bugs);
- the direct `CommitChecks.Refusal` and `IndependentReview.Parse` rows, ported as dry-run rows.

## Out of area, and where each cut goes

| Deleted at `51d4bdaa8` | What it tests | Goes to |
|---|---|---|
| `review-pass-grammar.feature`, the `pr-ready` half | `dydo pr-ready` reading the same PASS grammar | guard-routes |
| `ReviewPassGrammarSteps.cs` | step bindings only the deleted feature used | deleted with it |
| The DR 065 ancestor-PASS, DYTEST-receipt and hand-shaped rules | unbuilt behaviour | DYD-3336 |

## Red-check record

Each plant was applied to the working tree by a driver kept outside the repo
(`/tmp/dyd3327/driver/plants.py` and `drive.py`). It ran the named tests with
`python3.14 DynaDocs.Tests/coverage/gap_check.py test --stack dotnet -- --filter <tests>` under the gate
lock and the 8G cap, on `a8b3a0cac`, then restored the bytes. After the last plant, `git status` showed the
production tree clean. 110 plants: 109 red, 1 equivalent. Three first went to a build error, not red
(IDE0051, IDE0052, IDE0060 on an orphaned member). They were rewritten to keep the member referenced and
re-run red: P12, P57 and P60. Most reds are an assertion on the exit, line or write. Some show the fake
GitHub refusing an unserved call, where the plant took the run past the check it removed, or to the wrong
repository: P08, P14, P36-P38, P53 and R11.

P32 is equivalent. `git check-ref-format --branch` refuses `feature//x`, `feature/x/` and `feature/x/.y` on
its own, so the regex's empty-segment rule has no outcome of its own.

Review round 1 ([DYD-3337](https://linear.app/bodnar-balazs/issue/DYD-3337)) failed `1f4faf8e2` on four
blockers. The fix added the rows above and 18 plants, R01-R18, run the same way on the fix's tree. All 18
went red. R01-R07 plant the write-path, DYD-535, DYD-1121 and unparsed-base gaps. R08 and R09 replace P93
and P94, whose method was split so that each tag is true. R10-R18 cover the seven methods no earlier plant
selected. A script lists every test method and the red plants that selected it: 72 of 72 are covered.

The plant tables are in [the plant record](./dyd-1741-merge-rebuild-plants.md).

## Hermeticity

Every row whose answer git or GitHub decides runs in its own checkout, a fresh `git init` with its own
origin URL, against `FakeGitHub`. No row reaches a real remote: a call nobody registered fails the row.

| Input | Read by | Fixture control |
|---|---|---|
| A `dydo.json` at or above the temp folder | the project walk-up | `FixtureRoot` refuses it at setup (Ha) |
| A git checkout above the temp folder | git | every scenario is its own repository (Hb) |
| `TMPDIR` with a quote, a space and `é` | allocation | only `FixtureRoot` reads it; paths go to git as arguments (Hc) |
| `HOME`, `XDG_CONFIG_HOME`, `GIT_CONFIG_GLOBAL` (an `insteadOf` to `evil.example`, hooks, signing) | git's URL rewrite and config | the scenario sets scratch homes through `HostIsolation` and restores them on dispose (Hd) |
| `GIT_DIR`, `GIT_WORK_TREE`, `GH_REPO`, `GH_HOST` | git, gh | cleared for the scenario; `dydo merge` also strips them (Hd, P14-P16) |
| The system git config, `PATH` | git | not controlled, as in the guard-hook record |

The driver `/tmp/dyd3327/driver/hostile.sh` builds each hostile folder fresh under
`/var/tmp/dyd3327-hostile/<run>`. It passes the hostile values to the test host through a `.runsettings`
file, runs the area under the gate lock and the cap, and diffs a listing of the folder before and after.

| Run | Area | Exit | Hostile folder after | Result |
|---|---|---|---|---|
| Ha | 242 fail at setup: `a dydo.json at …/Ha/dydo.json sits above the temp folder` | 1 | unchanged; no `foreign-dydo` | `run-1797491603289-c77216c1` |
| Hb | 242 passed | 0 | unchanged | `run-1797491627500-0fdf9c71` |
| Hc | 242 passed | 0 | unchanged | `run-1797491650092-170aada3` |
| Hd | 242 passed | 0 | `xdg/Reqnroll/userid` only (the framework's); no hook marker | `run-1797491670929-f45ede96` |
| Hd with the scenario's isolation planted off | 242 failed: the hostile `GIT_DIR` took over the scenario's own git | 1 | `xdg/Reqnroll/userid` only | `run-1797491708098-aa010f7e` |
| Hd on the round-1 fix | 264 passed | 0 | `xdg/Reqnroll/userid` only; no hook marker | `run-1797493072044-6dccf740` |

The repository rows set `GIT_DIR`, `GIT_WORK_TREE`, `GH_REPO` or `GH_HOST` and restore the value they
found. `GH_HOST` is not one the scenario swaps, so a runner's own value comes back (DYD-3339).

## Counts and times

Same runner and host, 2026-12-17, `gap_check.py test --stack dotnet -- --filter <area>`, gate lock and cap.

| | Cases (rows) | Test duration | Wall |
|---|---|---|---|
| Old area at `51d4bdaa8` | 82 methods in 6 classes + 3 scenario outlines, 260 rows | 2 s | 20 s |
| New area | 68 methods in 7 classes, 242 rows | 2 s | 23 s |
| New area after the round-1 fix | 72 methods in 7 classes, 264 rows | 2 s | 19 s |

Full suite on the first candidate's tree: 4826 passed, 39 skipped, 0 failed, 5 m 25 s, exit 0
(`run-1797491825941-b1416527`). On the round-1 fix's tree: 4848 passed, 39 skipped, 0 failed, 4887 total,
4 m 51 s test duration, 305 s wall, exit 0 (`run-1797493087102-2e8ac88b`).

## Host refusals

These are recorded, not retried:
- The comparison of the installed skills with the feature branch's copies was refused for variable
  expansion. That step was not run.
- `git worktree remove` of the timing checkout `/tmp/dyd3327/before` was refused as a destructive git
  deletion. It is left for its owner to archive.
- A `grep` of `.github/workflows/ci.yml` was refused as a test run. Which classes the Windows CI job
  selects was not checked here; hosted CI shows it.
- Two cd-chain blocks and one Python-on-stdin block named their supported route: no `cd`, and a file
  edit to the scratch driver. That route was taken once for the same task.

## Related

- [Review evidence](./_reviews.md)
- [The plant record](./dyd-1741-merge-rebuild-plants.md) - every plant, its tests and its red rows
- [DYD-1734 guard-hook rebuild](./dyd-1734-guard-hook-rebuild.md) - the method this record copies
