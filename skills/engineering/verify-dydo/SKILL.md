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
listed as `PASSED` in `control_dydo.py`: programs, temporary folder, shell, language and network. So the
user's global Git and NuGet settings do not apply. The three identity reads (`IDENTITY_READS`) get the
caller's environment whole: they see the checkout as the user's own Git does, and write to no home.

Children share NuGet's package folder with the user: `NUGET_PACKAGES` or else `~/.nuget/packages`. The
build takes packages from there without a download and, like any `dotnet build`, adds a missing one.
It skips NuGet's vulnerability audit, which would need the network on every launch.

On Windows no variable moves the profile folder. There `init` gets a `SHELL` it does not know, so it
edits no profile; what else a child writes to that folder is unproved.

Machine-mode storage lies in the throwaway home on Linux only. On Windows and, by .NET's source, on macOS
no variable that the driver sets moves it, so a mode setter would change the user's **real** mode, for
every agent on the machine. The driver never executes one.

On a systemd host, run each drive and probe capped too: `[env MSBUILDDISABLENODEREUSE=1 DOTNET_CLI_USE_MSBUILD_SERVER=0 UseSharedCompilation=false] systemd-run --user --scope --slice=<agent slice> -p MemoryMax=4G -p MemorySwapMax=0 -p OOMPolicy=continue timeout 120 <cmd>`. A cap hit is a finding; never raise the cap.
Use your session's agent slice: the nearest `.slice` in `/proc/self/cgroup` within the user manager
(on a T3 host, for example, `app-t3code-agents.slice`; a nearer session slice takes precedence).
Omit `--slice` where no agent slice exists. Use the bracketed env prefix for .NET commands, without the brackets.

All commands below must run inside the host's shared suite slot. On the commissioned Windows
machine, wrap each argv using the LC checkout's existing runner (keep this parent alive):

```python
import subprocess
import sys
from pathlib import Path
sys.path.insert(0, "C:/Users/User/.t3/worktrees/LC/t3-6a75af47")
from tools.testing.runner import suite_slot
command = [sys.executable, "skills/engineering/verify-dydo/scripts/control_dydo.py", *sys.argv[1:]]
with suite_slot.book(subprocess.list2cmdline(command), worktree=Path.cwd()):
    result = subprocess.run(command, capture_output=True, text=True,
                            creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    sys.stdout.write(result.stdout)
    sys.stderr.write(result.stderr)
    raise SystemExit(result.returncode)
```

Save that wrapper as `artifacts/verify-dydo/queued-control.py`; invoke it from the checkout with
`python artifacts/verify-dydo/queued-control.py launch`. Preserve inherited `LC_SUITE_SLOT_TICKET`. On another host,
use its approved queue adapter; do not invent a second lock namespace. The driver itself does
not book a slot. Direct driver invocations below describe the argv the wrapper launches.

```text
python skills/engineering/verify-dydo/scripts/control_dydo.py launch
```

The first JSON line names the allocated `run` and `evidence`. Save the absolute run path as RUN.
Exit 0 means the build, init, installed hook and version check succeeded. State persists across
calls under the system temporary directory's `dydo-verification/<run-id>/`. Each call starts
short-lived hidden children in an owned Windows Job Object, including all descendants. Git reads
have a 30-second deadline, builds 600 seconds, and CLI commands 120 seconds. Teardown has a
10-second deadline. Timeout or interruption terminates the owned job and checks exit and output
drain before scratch cleanup. Unconfirmed process cleanup retains scratch for inspection.
On Linux and macOS the owner holds the child's session and process group instead of a job, so a
descendant that leaves the group is not contained. macOS has no runtime proof.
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
candidate CLI and retains each command's receipt. Linux archive
proof uses the executable SafeDelete test journeys. The installed Claude marker is read from
the fixture's real init output; synthetic events prove the host-independent warning/retry protocol,
never role authentication, human approval or the live officer workflow.

## Evidence

Meet `maintain-verification-skill`'s Proof bar: observe the action and resulting state yourself,
return exact commands, raw exits and the candidate identity. Each build and fixture command writes argv,
cwd, stdin, stdout, stderr and exit to RUN/evidence. Git identity reads use the same owner and receipts.
Each command's adjacent directory retains raw streams and `result.json`: root identity, held
descendant handles, job accounting, failure category and cleanup confirmation. Timeout/interruption
receipts point to these partial streams. Abrupt owner termination closes its job, but cannot promise
a final receipt or scratch cleanup; inspect retained evidence before recovery. Init checks generated-file hashes and proves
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
is absent. It is repeatable and works after a failed launch. Confirm RUN/evidence still contains
the command logs and cleanup receipt. A busy run belongs to the live driver; do not remove its
lock or another run's resources. The driver makes no schedule or global installation. On Linux a run
leaves the user's home as it was, except for packages NuGet had to add to its folder.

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
`scripts/officer_transition.py` is the officer-transition driver above; its unit tests are
`DynaDocs.Tests/coverage/tests/test_officer_transition.py` and launch no agent.
`scripts/owned_process.py` is its internal adapter over `DynaDocs.Tests/coverage/windows_job.py`;
it supplies guard stdin and orderly interruption receipts using the existing job primitives,
and has no standalone command interface. For boundary and real descendant-lifetime tests, run
`python -m unittest discover -s DynaDocs.Tests/coverage/tests -p "test_control_dydo*.py"`
through the same queue. Full .NET gates additionally obey the machine's fullsuite/heavy lock policy.
