---
area: project
type: reference
---

# DYD-3322 - The archive tests, rebuilt from the spec

[DYD-3322](https://linear.app/bodnar-balazs/issue/DYD-3322), one area of
[DYD-1741](https://linear.app/bodnar-balazs/issue/DYD-1741), on base
`107394cea9eddfb8512ce22e068798328633ece4` (`origin/feature/dydo-4-0-0`). It copies the method in
[DYD-1734's record](./dyd-1734-guard-hook-rebuild.md). The area is cut into four parts on one branch,
`dyd-3322-archive-rebuild`. This record is the authors'; it claims no independent review. Part 1 is
[DYD-3372](https://linear.app/bodnar-balazs/issue/DYD-3372): the wipe, this behaviour list, the
isolated base, and the command-line and guard rows. Part 1's plant table is in
[the companion record](./dyd-1741-archive-rebuild-plants.md). Part 2,
[DYD-3393](https://linear.app/bodnar-balazs/issue/DYD-3393), has a record of its own:
[part 2](./dyd-1741-archive-rebuild-part2.md). So does part 3,
[DYD-3394](https://linear.app/bodnar-balazs/issue/DYD-3394): [part 3](./dyd-1741-archive-rebuild-part3.md).
Part 4 is cut in three. 4a, [DYD-3395](https://linear.app/bodnar-balazs/issue/DYD-3395), rows
remote choice and GitHub eligibility: [part 4a](./dyd-1741-archive-rebuild-part4a.md). 4b,
[DYD-3433](https://linear.app/bodnar-balazs/issue/DYD-3433), rows the leased remote delete, its
rechecks and remote restore: [part 4b](./dyd-1741-archive-rebuild-part4b.md).
The [repair record](./dyd-1741-archive-rebuild-fix1.md) covers the changes after both reviews,
the parameter finding and the limits of the evidence. The counts below describe the original parts.

### Original plant results at `d85c9a831`

Count each Result cell once, including fixture plants. Fractions show failed tests over selected
tests within a run. Later repairs and follow-up runs are separate.

| Part | RED | GREEN | TIMEOUT | Rows |
|---|---|---|---|---|
| 1 | 49 | 1 | 0 | 50 |
| 2 | 48 | 7 | 1 | 56 |
| 3 | 20 | 5 | 0 | 25 |
| [4a](./dyd-1741-archive-rebuild-part4a-plants.md) | 60 | 8 | 0 | 68 |
| 4b | 32 | 4 | 0 | 36 |
| Total | 209 | 25 | 1 | 235 |

Part 1 has 17 command, 22 guard and 11 fixture results. Its
[original summary](https://linear.app/bodnar-balazs/issue/DYD-3372#comment-ae5c21cd-8954-4781-af43-4a540a0854c3)
reported 47 results and 46 RED, three fewer RED than the table.

## Wipe

`62b43b9c2` deletes the eleven old files: the nine the ticket lists, the feature's step file, and
`SafeDeleteFakeT3Policy.cs`, a helper only they used. Every trap pass reads them at `107394cea`.

## Spec → behaviour list

Sources: `dydo/reference/dydo-commands-worktrees.md` (`dydo archive` and its four subcommands),
`dydo/understand/guard-system-enforcement.md` (Archive-before-delete guard), Exit Codes in
`dydo-commands-utilities.md`, and DYD-1029's contract. The last column names the part that rows the
behaviour; parts 2 to 4 may refine their own rows.

| # | Behaviour the spec promises | Part |
|---|---|---|
| B01 | The usage forms: `branch <name>` and `worktree <path>` with `--remote` and `--dry-run`; `list`; `restore <id>` with `--branch`, `--path` and `--remote` | 1 |
| B02 | Exit 0 on success, 1 on a validation error, 2 on a tool error | 1 |
| B03 | The selected upstream chooses only the remote; only the same-name remote ref is targeted; a differently named upstream is reported as kept | 4 |
| B04 | With no upstream: origin, else the sole remote, else `--remote` is required | 1 (ambiguous, named), 4 (upstream, origin, sole) |
| B05 | A local repository needs no remote | 2 |
| B06 | The remote's live default, `feature/*` and open PR heads and bases are protected | 4 |
| B07 | `gh` must establish complete eligibility; offline, failed or unsupported lookups keep the local target | 4 |
| B08 | Public: the exact ref's complete open-PR head associations, forks included, plus the repository's own head and base listings | 4 |
| B09 | Private: only closed-world authority (`fork=false`, `forks_count=0`, consistent visibility and identity); internal, private forks, private with forks, incomplete or error responses refuse | 4 |
| B10 | An initially absent same-name ref: eligible only in a public or closed-world repository, with own listings proving no PR uses the name; no push; any other unproved absence refuses | 4 |
| B11 | 30 s, 8 MiB and 100 pages per connection; exhaustion refuses | 4 |
| B12 | Identity, visibility, fork metadata, OID and eligibility rechecked before each destructive step; metadata reread after paging, before the leased push | 4 |
| B13 | After its own leased delete, a recreated ref (even at the old OID), changed metadata or a failed lookup stops the remaining deletions and keeps the archive; the recreated ref is never deleted | 4 |
| B14 | Remote history is fetched into a temporary ref before a real archive | 4 (moved from 2: it needs a remote) |
| B15 | Dry-run prints intent and estimates; it fetches, archives and purges nothing and labels missing remote objects unknown/lower-bound | 1 |
| B16 | Entries live in `<absolute git common dir>/dydo/safe-delete-archive/<id>/`, shared by linked worktrees | 1 (the path), 3 |
| B17 | A versioned manifest, a nonempty self-contained bundle, every tip's ID and OID, reflog and per-worktree metadata, payload hashes | 2 |
| B18 | A worktree entry holds every file (ignored and untracked), empty folders, link and permission metadata, the index and a pack of its objects; no commit is made; partially staged and working versions stay distinct | 2 |
| B19 | The proof imports into a fresh object store with no alternates and no inherited git environment, and verifies files, index and status before publishing or deleting | 2 |
| B20 | Saved file-mode, case, symlink and line-ending settings reach the proof repository and the restored `config.worktree`; restore never changes shared or global settings, and refuses when they differ and worktree config is off | 2 (DYD-1133 trap) |
| B21 | Deletion order: leased remote delete, worktree removal, compare-and-swap local branch delete; final snapshot, ref and activity rechecks | 2, 4 |
| B22 | Busy probe on Linux; unsupported platforms refuse worktree removal; a stranded probe locks the registration and names the recovery | 2 |
| B23 | A failed later step keeps the verified archive, reports what remains and exits 2 | 2 |
| B24 | Main, current, locked, missing and in-use worktrees, checked-out branches and authoritative defaults are protected | 2 |
| B25 | In-progress operations, shallow, partial or borrowed history, LFS and gitlinks, initialized nested repositories and unsupported metadata refuse before deletion | 2 |
| B26 | Unix symbolic links are recorded without traversal; special files, hard links, extended metadata and foreign ownership refuse | 2 (DYD-1134 trap) |
| B27 | Windows reparse points, streams, hard links and security descriptors | none: not tested (Balázs, 16 Dec) |
| B28 | T3 targets under default, configured and previous roots and `/.t3/worktrees/` are retained; unreadable settings refuse | 2 |
| B29 | Restore is local, and never overwrites a branch, a path or a conflicting recovery ref | 3 |
| B30 | The primary branch at its original local (or remote-only) tip; a worktree at its saved HEAD, detached unless `--branch` | 3 |
| B31 | Every tip under `refs/dydo-restored/<id>/<tip-id>`, listed with its mapping; identical recovery refs accepted | 3 |
| B32 | `--branch` renames only the primary branch; `--path` reconstructs elsewhere | 3 |
| B33 | `--remote` recreates only the absent original same-name ref with a create-only lease; an existing ref refuses | 4 |
| B34 | Archives remain after restoration and after failures | 3 |
| B35 | Retention is 30 calendar days with explicit UTC creation and expiry | 3 |
| B36 | Only real `archive branch` and `archive worktree` runs purge, and only complete entries strictly past expiry; list, restore, help, dry-run and inactivity never purge; no size eviction | 3 |
| B37 | Malformed or incomplete entries are kept with diagnostics; linked containers, corrupt or empty payloads and traversal fail closed | 3 |
| B38 | The space reserve (`configuration.md`) | 2 |
| B39 | `list` shows identities, expiry, completeness, deletion progress and recoverable tips, and never purges | 1 (identity, exit 0, creates nothing), 3 |
| B40 | The guard passes archive, list and restore for agents and subagents | 1 |
| B41 | Codex prefix rules for `dydo` and `dydo.exe` | setup area: `InitHostTests` rows the archive rule |
| B42 | The guard refuses, with an archive command hint: `git branch -D`, combined delete and force flags, `update-ref -d refs/heads/…`, deletion pushes (`--delete`, `-d`, `:refs/heads/…`, `+:refs/heads/…`), `push --prune`, `push --mirror`, plain and forced `worktree remove` | 1 |
| B43 | It examines global git options, absolute executable paths and every segment of a compound command | 1 |
| B44 | Nonforced `git branch -d` stays allowed | 1 |
| B45 | No global guard bypass or environment switch | none: a negative with no input to try |

## Part 1: rows

`DynaDocs.Tests/Integration/Archive/`, 6 files:

- **`ArchiveCommandLineTests`** (B01, B02, B04, B15, B16, B39): help per form; eight usage errors
  exit 1; seven tool errors exit 2; the ambiguous remote names `--remote`, and the named remote is
  the one `gh` is asked about; dry-run of a branch and a worktree; dry-run with the remote ahead;
  `archive`, `list` and `restore` with exit 0, branch and worktree; `list` with no archives. Every
  refused and dry row asserts the repository's refs, worktrees and archive root unchanged.
- **`ArchiveGuardTests`** (B40, B42–B44): seven lanes. Claude Bash at the top level and from a
  sub-agent; Claude PowerShell; Codex `shell_command`; Codex `exec` (`bash -lc`) at the top level and
  from a sub-agent; Codex `local_shell` argv, which carries no compound command. They cross 7 archive
  commands, 25 deletion forms and 8 twins.
- **`ArchiveFixtureTests`**: the base itself (below).

Expected values come from the spec: the option names, the exit-code table, "unknown/lower-bound",
"--remote", the entry path, and "dydo archive" as the guard's hint. The dry-run rows assert the
output names the target and holds a number and "proof", from "archive/proof estimates".

At `107394cea`, `SafeDeleteGuardTests` and the last `safe-delete.feature` outline shared 18 command
strings. The outline called `BashCommandAnalyzer` directly with the Unknown dialect. Part 1 tests
the hook instead. At `d85c9a831`, `ArchiveGuardTests` keeps 14 strings, including the compound
command. The other four changed as follows.

- `git -C repo push origin --delete topic` is absent. Separate rows use `git -C repo branch -D topic`
  and `git push origin --delete topic`.
- `git branch -d merged-topic` becomes `git branch -d topic`.
- `dydo archive worktree tree` becomes `dydo archive worktree ../tree`.
- `dydo archive restore ID` becomes `dydo archive restore 20261217T000000Z-id`.

The old hook test ran five envelopes both at top level and as a worker. Part 1 drops the Claude
PowerShell worker, both Codex `pwsh -Command` lanes and the Codex argv worker. Codex used the
`Bash` tool. Its `bash -lc` calls now use `exec`, its top-level argv uses `local_shell`, and
`shell_command` adds a top-level string. Neither version sends compounds as direct argv.
The new payloads omit `cwd` and worker `agent_type`. G01–G20 cover the rebuilt rows only.

The feature's two dry-run policies map to B15. Later parts own the remaining trap passes.

## The isolated base

`ArchiveHost` and `ArchiveCaseBase` copy the guard-hook controls (`FixtureRoot`, `HostIsolation`) and
add the archive's inputs. dydo runs `git` with every `GIT_*` stripped, so git reads the user's config
under HOME, and runs `gh` from PATH.

| Input | Read by | Control | Proved by |
|---|---|---|---|
| A `dydo.json` at or above the checkout | the config's walk-up | `FixtureRoot`; setup asserts none | as in DYD-1734 |
| A `.git` above the checkout | git | Every row runs in its own `git init` checkout, which git finds first | every row |
| `HOME`, `CLAUDE_CONFIG_DIR`, `CODEX_HOME` | git's user config, the T3 policy's `~/.t3` | Scratch (`HostIsolation`) | `Git_ReadsTheScratchConfig`, F10 |
| The user's git config | git: `init.defaultBranch` decides the protected default; signing, hooks | Scratch `~/.gitconfig`: identity, `init.defaultBranch=main`, no signing, an empty `core.hooksPath`, no auto gc | F10 |
| `XDG_*`, `GH_*`, `GITHUB_TOKEN`, `BASH_ENV`, `ENV`, `CDPATH`, proxies, `SSH_AUTH_SOCK`, `SSH_ASKPASS`, `T3CODE_HOME` | git, gh, ssh, a shell, the T3 policy | Cleared; `GH_CONFIG_DIR` scratch | `HostVariable_IsCleared` (24 names), F01–F05 |
| Every `GIT_*` | git | Cleared; dydo's own git strips them too | `HostVariable_IsCleared` |
| `PATH` | which `gh`, `git` and `ssh` run | One scratch folder: the fake `gh`, the fake ssh, a link to the machine's git. No real `gh`, no `ssh`, no PATH entry the host gave | `FakeGh_…`, `GitHubRemote_…`, F06 |
| A fixture folder holding the PATH separator | the PATH value | Refused before allocating, naming the folder | `UnusableFixtureFolder_…`, F07 |
| A fixture folder under `/.t3/worktrees/` | the T3 policy | Refused before allocating | F08 |
| GitHub | eligibility | The fake `gh` answers by request kind and page cursor; unscripted requests exit 98 | `FakeGh_…`, F11 |
| A git remote | fetch, `ls-remote`, push | `git@github.com:<slug>.git` with `core.sshCommand` set in the checkout's own config to the fake ssh, which serves a bare repository in the case | `GitHubRemote_…`, F09 |
| `SHELL` | not read by archive; the guard reads it only for mode-set | Pinned to `/bin/sh` in archive cases | none needed |
| The system git config and attributes | git | The wrapper sets `GIT_CONFIG_NOSYSTEM` and `GIT_ATTR_NOSYSTEM` for fixture and product Git. Setup checks both config views and the effective remote URLs | B1 setup refusals and `RewrittenGitHubRemote_…` for the pre-push check. Two proof-only rows remain in `36c5b9ce8` |
| Free space | the 5 GiB and 10% reserve | Not controlled for ordinary rows: a host below it refuses every real archive; the reserve rows use the `Space` seam (fix 1) | a host difference |

The in-process runner builds the root command inside the console capture: `dydo archive` takes its
output writer when it is built, as a user's process does at start.

### Hostile runs

The driver is kept out of the repo. It builds each hostile folder fresh under
`/var/tmp/dyd3322-hostile/<run>`, lists it, and runs the whole area once. The hostile values reach
only the test host, through a `.runsettings` file's `EnvironmentVariables`. It then lists the folder
again and diffs the two listings. Each run used the gate lock and the 8G cap, on the working tree
committed as `df68fea3c`.

"Ha's profile" means:
- `HOME` and `XDG_CONFIG_HOME` git configs set `init.defaultBranch=topic`, `commit.gpgsign=true`,
  failing marker hooks, a marker `core.sshCommand`, and `insteadOf` rewriting `git@github.com:`;
- `~/.t3` and `T3CODE_HOME` settings make `/tmp` and `/var/tmp` T3 roots;
- `BASH_ENV` and `ENV` are a marker script;
- every proxy points at `127.0.0.1:9`;
- `GH_TOKEN`, `GITHUB_TOKEN`, `GH_REPO`, `GH_HOST` and `SSH_AUTH_SOCK` are set;
- `GIT_SSH_COMMAND` and `GIT_CONFIG_GLOBAL` are hostile;
- `PATH` starts with a marker `gh` and `ssh`.

| Run | The test host's environment | Area | Hostile folder after |
|---|---|---|---|
| Ha | Ha's profile | 332 passed | Reqnroll's `xdg/Reqnroll/userid` only; no marker |
| Hb | `TMPDIR` is a git checkout | 332 passed | unchanged |
| Hc | `TMPDIR` is `…/we"ird dir é: colon` | 56 fail at setup with "the fixture folder … holds ':', which a PATH entry cannot"; the 276 guard rows pass | unchanged; the temp folder is empty |
| Hd | `TMPDIR` is `…/home/.t3/worktrees/project` | 56 fail at setup with "… sits under a /.t3/worktrees/ folder"; the 276 guard rows pass | unchanged; the temp folder is empty |
| He | Ha's profile, with `TMPDIR` a git checkout | 332 passed | Reqnroll's `userid` only; no marker |

Hc and Hd fail by design: refusing beats falling back (DYD-1734 step 13). Each of the 112 failures
is the setup refusal, none a row's answer. The `userid` file is Reqnroll's telemetry id, written when
the test assembly loads, as DYD-1734's record explains.

## Out of area

| Deleted rows at `107394cea` | Goes to |
|---|---|
| `Services/LinkSafeDeleteTests` (DYD-362: deleting a tree removes a link, never its target) | clean, DYD-3324: `LinkSafeDelete` serves `dydo clean` and the Docs fixtures, not `dydo archive` |
| `SafeDeleteGuardTests.InitGeneratedCodexRules_AdmitAllArchiveForms` and the feature's "init archive prefix rules" | Setup (B41, DYD-3323). `InitHostTests` checks the archive prefix for both executables. It omits the literal command examples. |

## Windows CI (the last part's)

Hosted CI fails on this branch until the last part updates two things:

- `ci.yml` `safe-delete-windows` filters `FullyQualifiedName~SafeDelete` and requires the classes
  `SafeDeleteTests`, `SafeDeleteBoundaryTests`, `SafeDeleteGuardTests`, `SafeDeletePolicyTests` and
  the feature's class. None exists now; the rebuilt classes are `Archive*`.
- `dotnet-platforms.json` `windows_tests` names five deleted methods, so the Windows preflight's
  declared-test check fails.

A change to `.github/workflows/` makes a PR one-way (DYD-3323's record), so the last part decides how.

## Findings

1. Every remote that is not GitHub refuses: dydo asks GitHub for eligibility and calls any other host
   "unsupported". That matches B07. A part-4 row should pin it.
2. A usage error exits 1 and a refusal exits 2, as the Exit Codes table says.

## Open after part 1

1. Hosted CI stays red until the last part fixes the Windows selection (above).
2. B45, no bypass switch, has no row: no input names a switch that does not exist.
3. P08 survived because a fourth check holds the promise (plant record). Part 3 owns traversal.
4. `ArchiveCommands_Pass` is planted only on the worker lane (G10). No single edit refuses an archive
   command on every lane without being a new rule.
5. Fix 1 isolated the system Git config. Free space still decides ordinary rows on a full host.
6. Parts 2 to 4 need a seam the root command lacks: the clock for expiry, and a T3 policy that
   admits a worktree. The old tests used `ArchiveCommand.Create(directory, dependencies, output)`.
   Each part decides where its rows enter.

## Refusals

The guard stopped three commands by form only, each with a prescribed route. Each route was used
once, for the same task, and its effect was checked:

1. An inline `python3 -c` read of `gh pr list` output. A script file then ran it.
2. An environment inspection with command and variable substitution. It was rerun with literal
   paths.
3. A commit message in a heredoc. It was committed with `-F` and a message file.

## Counts and times

| | Methods | Rows | Test duration |
|---|---|---|---|
| Old area at `107394cea` | 75 in 8 classes, plus 7 scenarios | about 328 (earlier audit) | unmeasured at this base |
| Part 1, `df68fea3c` | 16 in 3 classes | 332 (27 command-line, 276 guard, 29 fixture) | 12 s |

The [earlier audit](https://linear.app/bodnar-balazs/issue/DYD-1520#comment-ec15f724-6516-495a-b34a-af7b689d1d1d)
reports 43.4 s summed across 328 cases at `07642b1f`. That sum cannot establish a before-and-after
change in runner duration. Part 1 used `python3.14 DynaDocs.Tests/coverage/run_tests.py -- --filter
FullyQualifiedName~DynaDocs.Tests.Integration.Archive`, under `/var/tmp/dydo-gate-lock.sh` and
`systemd-run --user --scope -p MemoryMax=8G -p MemorySwapMax=0`, on this host.

The full suite ran once, on `df68fea3c` plus this record's uncommitted text (no code differs). It
used plain `run_tests.py` under the same lock and cap: `Passed! - Failed: 0, Passed: 4724,
Skipped: 39, Total: 4763, Duration: 4 m 16 s`, exit 0.
