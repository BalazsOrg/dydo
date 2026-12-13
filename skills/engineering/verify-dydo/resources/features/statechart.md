# Check a statechart (pending driver support)

**Blocked.** For a drive request, report that `control-dydo` has no supported named
statechart journey and stop.
The [worker-lane journey](worker-lane.md) sends command text to the guard. It never runs a chart.

## What the journey must prove

The installed statechart skill uses `dydo statechart` to check a bounded TLA+ model with TLC.
The following expectations need live evidence on the candidate.

- **First run.** In a fresh owned project with the installed skill, use a small valid model
  and matching config. Missing prerequisites should give exit 3 and an `approval-required`
  event with the saved request, locked plan and `installAndContinue` arguments.
  Submit those exact arguments for normal host authorization. If denied or unavailable,
  preserve the request and record the host result without claiming a continuation exit.
- **Success.** The authorized continuation should check the original inputs. Ready dependencies
  should allow the same check in a new output directory without another installation
  or approval. For this small model, expect exit 0, `report.md` and `chart.mmd`.
  Compare the state and step counts with the fixture.
- **Invalid chart.** With dependencies ready, a malformed model and valid config should
  give exit 2 with a diagnostic.
  A valid model that breaks an invariant is a different case.
- **Missing input.** An absent model file should give exit 2 and identify the missing path.
- **Interrupt.** A foreground interrupt during a check should cancel it. Record the raw exit
  and diagnostic. Handled cancellation should give exit 130 and preserve any pending request.
- **Cleanup.** Confirm that cleanup removes owned scratch only after all owned processes exit.
  If exit is uncertain, expect retained scratch and a recorded reason. A symlink in the stage
  pointing outside it must leave the target sentinel untouched. Confirm that `RUN/evidence`
  still holds the receipts after each case.

## Historical example

DYD-431 A-06 at `d8ca1786` recorded 3 states, 2 steps, Mermaid, SVG and a report.
Those results apply only to that run. Check SVG output when the fixture includes rendering.
