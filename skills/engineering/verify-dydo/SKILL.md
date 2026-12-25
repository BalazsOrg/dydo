---
name: verify-dydo
description: Verify DynaDocs CLI and guard journeys in owned disposable projects, with retained evidence. Use for runtime proof, release inquisition or a mapped regression.
---

# Verify DynaDocs

Use the [feature map](resources/features/README.md). This driver covers the CLI; the viewer,
live officer workflows and pending release prerequisites need their own proof.

## Launch

From the candidate checkout, use the CPython pin in
`DynaDocs.Tests/coverage/.python-version`, Git and .NET 10 already installed. No authentication,
server, port or global installation is needed. Launch builds this checkout once in Release with
compiler servers disabled, creates an ordinary mock Git repository, and runs real `init claude`.

Every child, that `init` included, gets a throwaway home inside the run's scratch folder; the Git reads
that identify the candidate are the one exception. `HOME`, `USERPROFILE`, `APPDATA`, `LOCALAPPDATA` and
`CODEX_HOME` point into the scratch folder. Of the caller's other variables a child gets only those
listed as `PASSED` in `control_dydo.py`: programs, temporary folder, shell, user name, language, network
and what .NET needs to start. So the user's global Git and NuGet settings do not apply.

The three identity reads (`IDENTITY_READS`) get the caller's environment whole, to see the checkout as the
user's own Git does; only the diff is always Git's own. Git itself writes to no home there. A hook or a
trace file that the user's Git settings or `GIT_*` variables name still runs, and may write there.

Children share NuGet's package folder with the user: `NUGET_PACKAGES` or else `~/.nuget/packages`. The
build takes packages from there without a download and, like any `dotnet build`, adds a missing one.
It skips NuGet's vulnerability audit, which would need the network on every launch.

All of this is proved on Linux only. On Windows it is unproved whether the throwaway home moves the profile
folder. So `init` gets there a `SHELL` it does not know, for which it edits no profile; other children may
write to the real folder.

Machine-mode storage lies in the throwaway home on Linux. On macOS, by .NET's source, no variable that the
driver sets moves it; on Windows that is unproved. On both, treat a mode setter as changing the user's
**real** mode, for every agent on the machine. The driver never executes one.

On a systemd host, run each drive and probe capped too: `[env MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=0 UseSharedCompilation=false] systemd-run --user --scope --slice=<agent slice> -p MemoryMax=4G -p MemorySwapMax=0 -p OOMPolicy=continue timeout 120 <cmd>`, with `timeout 900` for `launch`, which builds. A cap hit is a finding; never raise the cap.
Use your session's agent slice: the nearest `.slice` in `/proc/self/cgroup` within the user manager
(on a T3 host, for example, `app-t3code-agents.slice`; a nearer session slice takes precedence).
Omit `--slice` where no agent slice exists. Use the bracketed env prefix for .NET commands, without the brackets.

The driver books no slot in any queue. Where your host queues heavy runs, run each command below
through that queue.

```text
python skills/engineering/verify-dydo/scripts/control_dydo.py launch
```

The first JSON line names the allocated `run` and `evidence`. Save the absolute run path as RUN.
Exit 0 means the build, init, installed hook and version check succeeded. State persists across
calls in `<run-id>/` under the system temporary directory's `dydo-verification-<uid>/`, or
`dydo-verification/` on Windows. On Linux and macOS that folder is yours alone, mode 0700, since
receipts hold the candidate's uncommitted changes; the driver refuses one that another user owns or
can enter.

Each call starts short-lived children. Git reads have a 30-second deadline, builds 600 seconds and
CLI commands 120 seconds; teardown has 10. At a deadline or an interruption the owner ends what it
holds, and checks exit and output drain before scratch cleanup. Unconfirmed process cleanup retains
scratch for inspection. What the owner holds depends on the platform:

- **Linux and macOS**: the child's session and process group. A descendant that moves to another
  session or group is not contained. SIGTERM and SIGHUP end a run as Ctrl-C does; a second signal
  changes nothing. After a SIGKILL of the driver its child runs on.
- **Windows**: a Job Object with all descendants, which closes with the driver.

Known limits, by reading; nothing ran there:

- **macOS**: `launch` refuses the default temporary folder, since a link leads to it. Set `TMPDIR` to a
  folder's real path.
- **Windows**: a child that cannot start, or a driver killed outright, locks its run for good, `cleanup`
  included. Launch a fresh run, and leave the locked one.

A linked path causes refusal, not recursive deletion.

## Doctor

```text
python skills/engineering/verify-dydo/scripts/control_dydo.py doctor --run RUN
```

Doctor checks checkout ownership, source identity, every built artifact's hash, the mock Git
directory, generated configuration hashes, the hook installed by init and the candidate's actual
`--version`. Run before trust;
drive also runs it. Editing or committing the candidate invalidates this run: clean it and launch
again. Another checkout, an unknown run, a concurrent drive or a symlink/junction is refused.

## Drive

```text
python skills/engineering/verify-dydo/scripts/control_dydo.py drive --run RUN --journey init-docs
python skills/engineering/verify-dydo/scripts/control_dydo.py drive --run RUN --journey guard
python skills/engineering/verify-dydo/scripts/control_dydo.py drive --run RUN --journey worker-lane
python skills/engineering/verify-dydo/scripts/control_dydo.py drive --run RUN --journey activation
python skills/engineering/verify-dydo/scripts/control_dydo.py drive --run RUN --journey archive
```

Only these named journeys exist. There is no arbitrary shell/CLI passthrough. Dangerous commands
and mode setters in guard journeys appear only in stdin payloads. The archive journey executes
real deletion only in its own disposable local repository, then prunes source objects and restores
the staged-only and working versions, ignored binary and empty directory. It uses the installed
candidate CLI and retains each command's receipt. The rest of archive's proof is the `Archive*Tests`
and `Clean*Tests` in `DynaDocs.Tests`; [archive](resources/features/archive.md) says what they own.
The installed Claude marker is read from
the fixture's real init output; synthetic events prove the host-independent warning/retry protocol,
never role authentication, human approval or the live officer workflow.

## Evidence

Meet `maintain-verification-skill`'s Proof bar: observe the action and resulting state yourself,
return exact commands, raw exits and the candidate identity. Each build and fixture command writes argv,
cwd, stdin, stdout, stderr and exit to RUN/evidence. Git identity reads use the same owner and receipts.
Each command's adjacent directory retains raw streams and `result.json`: root identity, the
processes observed (on Windows, held handles and job accounting), failure category and cleanup
confirmation. Timeout and interruption receipts point to these partial streams. A driver killed
outright leaves no final receipt and no scratch cleanup: see Cleanup. Init checks generated-file hashes and proves
a broken link fails then passes after restoration. Guard checks a sentinel survives. Worker-lane records each sub-agent verdict in
`worker-lane-verdicts.json`. Activation
records its protocol-only limit; parser seam readback belongs to the separately named .NET tests.

Keep RUN/evidence and the candidate source SHA together in the handoff. The retained
`candidate.json`, build log and invocation evidence survive cleanup. Copy durable proof out
of temporary storage before its host retention expires. No secrets or external service accounts
are needed. If a drive contradicts the map, use `maintain-verification-skill`; report product
regressions without changing production code during the proof pass.

## Cleanup

```text
python skills/engineering/verify-dydo/scripts/control_dydo.py cleanup --run RUN
```

Cleanup validates the exact run and its tree, deletes only RUN/scratch, and records that scratch
is absent. It is repeatable and works after a failed launch, but for the Windows limits above. Confirm RUN/evidence still contains
the command logs and cleanup receipt. The driver makes no schedule or global installation. On Linux
the driver leaves the user's home as it was, except for packages NuGet had to add to its folder and what
the user's own Git settings or `GIT_*` variables write during the identity reads.

A busy run belongs to its live driver; leave its `busy` file and other runs alone. On Linux and macOS
a dead driver's `busy` file blocks nothing: the next command takes the run over, unless the dead
driver's child still runs. Then it names the processes; end them if they are yours, and clean up again.
A driver killed in the instant between a child's start and its first receipt leaves nothing that names
the child, and the next command would work beside it. So after a SIGKILL, look for the child yourself.

## Officer transition

On Linux, a real headless officer runs muster `on` and morning brief `off` against a scratch mode
store, taking DYD-433's warning/retry route itself; [machine-mode](resources/features/machine-mode.md)
says what it observes. Each run spends real model budget once and is never retried:

```text
python3 skills/engineering/verify-dydo/scripts/officer_transition.py campaign --cases nudge codex failed
python3 skills/engineering/verify-dydo/scripts/officer_transition.py evaluate --evidence artifacts/dyd435/<run>
```

`evaluate` rebuilds and re-judges each run from its retained raw sources without relaunching any
agent; evidence written before the receipt channel has no `run.json` and is skipped, and runs of the
pre-DYD-433 route are left unjudged. The officer and every `dydo` call run in a scratch home, but
`campaign`'s Git reads and its `dotnet build` still run in the user's own.

## Helpers

`scripts/control_dydo.py` is the executable helper; its entire interface is shown above.
`scripts/run_folder.py` holds a run's folder and its `busy` lock. `scripts/posix_owner.py` owns each
child on Linux and macOS, and `scripts/owned_process.py` on Windows, over
`DynaDocs.Tests/coverage/windows_job.py`. None of the three has a command interface.
`scripts/officer_transition.py` is the officer-transition driver above; it has no tests.

The driver's tests cover cleanup, doctor, launch's environment, signals, deadlines and a dead driver
on Linux. Windows and macOS are untested. Run them with
`python -m unittest discover -s DynaDocs.Tests/coverage/tests -p "test_verify_dydo*.py"`
through the same queue. Full .NET gates additionally obey the machine's fullsuite/heavy lock policy.
