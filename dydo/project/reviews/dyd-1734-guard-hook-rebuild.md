---
area: project
type: reference
---

# DYD-1734 - The guard-hook tests, rebuilt from the spec

[DYD-1734](https://linear.app/bodnar-balazs/issue/DYD-1734) on base
`b8b423ae7b705f51701cee6de28be53fced6bd71`. This record is the author's; it claims no
independent review. The worked example for rebuilding a test area under the DYD-1722 rulings. Copy the method for the
next guard areas. See "Counts and times" in the method continuation.

## The rule it applies

A test stays only if a realistic boundary test would not go red for the same bug, and the bug
happens in practice. Resolution is no reason to keep a test (Balazs, DYD-1722). So nothing old is
migrated: the area is rebuilt from the spec at its boundary, and an old test survives only as a
*ported trap*, a new boundary case carrying the bug's exact input.

## The method, as it ran

Start with [steps 1 to 12](./dyd-1734-guard-hook-rebuild-method.md).

### Steps 13 and 14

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
      root itself. `TMPDIR` pointed to a symlink under `/var/tmp` that led to `/`.
      `FixtureRoot` resolved to `/`. On a runner that runs as root, setup would have created
      `/dydo-integration-test-*`, `/dydo-host-*` and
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

[Deleted rows and their destinations](./dyd-1734-guard-hook-rebuild-method.md#out-of-area-and-where-each-cut-goes)

## Counts and times

[Area and full suite results by round](./dyd-1734-guard-hook-rebuild-method.md#counts-and-times)

## Red-check record

Each plant ran `python3.14 DynaDocs.Tests/coverage/gap_check.py test --stack dotnet -- --filter
<the tests selected>` under the memory cap, on `cdcf82349` (P46 on `a49a6a988`). The label names
the break; the exact old and new text of every plant is in the driver posted on DYD-1734. Below:
the tests selected, where it was planted, the red run's summary line and its first failure. Every plant was restored by its bytes; the green re-run after the last one passed 138/138.
An allowed call where a deny is due shows as a `JsonReaderException`: the deny assertion parses an
empty stdout.

1. [Plants P01 to P58](./dyd-1734-guard-hook-rebuild-plants-01.md)
2. [Plants P59 to P120 and reruns](./dyd-1734-guard-hook-rebuild-plants-02.md)
3. [Rounds 1 to 6 and final results](./dyd-1734-guard-hook-rebuild-rounds.md)

### The hermeticity checklist

Every environment input that the guard, `dydo init` or the daily validation reads, and how the
fixture controls it. The factory copies this list for the next areas: an area's fixtures control
each input its code reads, or the record says why not.

| Input | Read by | Fixture control | Proved by |
|---|---|---|---|
| A `dydo.json` at or above the project | init (refuses), the guard's config, the daily validation (its root) | `FixtureRoot` refuses a temp folder with one at or above it, on its own path or its real path, and names the file; nothing is allocated elsewhere. Setup asserts none is above the project and that init succeeded | H1, H2, Ra, Rf, P110, P110b, P111, P111b |
| A `.git` at or above the project | git, in the PR-ready check and the body-file read | Every PR-body row runs in its own pushed checkout; the spawned DYD-675 push is refused by the dangerous-pattern check before any git lookup | Rb, Rf, P108 |
| `TMPDIR` (`TMP` on Windows) | the fixtures' own allocation; not the guard | Read once, by `FixtureRoot`, which allocates under its real path. Every case gets that root through its constructor (`IntegrationTestBase(parent)`, `HostIsolation(parent)`). Fixture setup leaves the variable unchanged. The decoy test sets it and restores it in a `finally`. Every fixture file is serialized; a backslash is kept off Windows | H1, H3, Rc, P109, P114-P116b, P114r-P116r, P118-P120 |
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
