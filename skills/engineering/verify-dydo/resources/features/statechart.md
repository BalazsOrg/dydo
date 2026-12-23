# Check a statechart (pending driver support)

**Blocked.** For a drive request, report that `control-dydo` has no supported named
statechart journey and stop.
The [worker-lane journey](worker-lane.md) sends command text to the guard. It never runs a chart.

## What the journey must prove

The installed statechart skill uses `dydo statechart` to check a bounded TLA+ model with TLC.
The following expectations need live evidence on the candidate.

- **First run.** Use a fresh owned fixture with the installed skill, a known missing
  prerequisite, a small valid model and matching config. Expect exit 3 and an
  `approval-required` event with the saved request, locked plan and `installAndContinue`
  arguments. Confirm that neither installation nor checking starts before host authorization.
- **Authorization.** Submit those exact arguments through the host's normal approval process.
  If authorization is denied or unavailable, confirm the request survives and neither installation
  nor checking starts. Record the host result without claiming a continuation exit.
  If authorized, confirm the exact continuation installs the missing locked prerequisites once
  and verifies them before checking the captured inputs.
- **Ready reuse.** Expect the same check offline in a new output directory without another
  installation or approval.
- **Success.** For both checks on this small model, require exit 0, `report.md`, `chart.mmd`
  and `chart.svg`. Compare state and step counts with the fixture. Every other emitted `.mmd`
  file must also have a matching `.svg` file.
- **Render failure.** Expect exit 2 with the report and Mermaid files retained.
- **Invalid chart.** With dependencies ready, a malformed model and valid config should
  give exit 2 with a diagnostic.
  A valid model that breaks an invariant is a different case.
- **Missing input.** An absent model file should give exit 2 and identify the missing path.
- **Interrupt.** For a foreground interrupt during a check, record the raw exit and any diagnostic.
  Confirm that any pending request survives. On POSIX, expect exit 130 for a handled SIGINT
  once both drain and cleanup are confirmed, even if silent. Exit 2 is possible if drain
  confirmation fails or if cleanup confirmation fails after a confirmed drain.
- **Cleanup.** Confirm that cleanup removes owned scratch only after all owned processes exit.
  If exit is uncertain, expect retained scratch and a recorded reason. A symlink in the stage
  pointing outside it must leave the target sentinel untouched. Confirm that `RUN/evidence`
  still holds the receipts after each case.

## Historical example

DYD-431 A-06 recorded 3 states, 2 steps, Mermaid, SVG and a report for its run on `d8ca1786`.
