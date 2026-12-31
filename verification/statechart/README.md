---
area: reference
type: reference
explains: ["verification/statechart/**"]
---

# Hand-written statechart properties

The captain's chart and model are written by hand in `statechart/captain/` (DYD-1437). Its properties
are kept here, in `captain/`, apart from the model they judge.
[captain/obligations.md](captain/obligations.md) records the requirements, the results and the model's
limits.

## Inputs and convention

The runner takes every module under `statechart/` that has its own `.cfg`.
`captain/CaptainProperties.tla` extends the model, and its adjacent `.cfg` registers the `PROPERTY`
checks. The runner copies the model and its configuration to scratch, changes only the entry points to
the observer wrapper, and appends this registration. No action is disabled, no bound is reduced, and
the runner adds no fairness assumption of its own.

## Run

The commands are in [the captain chart's README](../../statechart/captain/README.md). The ordinary run
is `run.py --machine captain`.

Each machine gets immutable copied inputs, a driver log, a statechart report,
raw TLC output and any per-property counterexample outputs. `runs.json` records
the clean source HEAD, runner hash, argv, input hashes, exits and semantic results.
It refuses a dirty checkout before running and blocks every result if the
checkout or HEAD changes during the run. An error, timeout, missing
report or unchecked property is blocked, never pass. The command exits nonzero
if any ordinary check fails. Keep output in scratch or upload it as a CI
artifact; never commit checker output (N14).

`--controls` uses the separately hand-written bad trace in
[controls.json](controls.json). It replaces only the scratch observer entry
points to inject a forbidden step, and must catch the named property. This is an
oracle sensitivity check, not a claim that the model takes that step, and not a
substitute for the ordinary run.

## Related

- [Captain chart obligations](captain/obligations.md)
- [Statechart skill](../../skills/engineering/statechart/SKILL.md)
- [Maintaining formal verification](../../skills/engineering/maintain-formal-verification-skill/SKILL.md)
