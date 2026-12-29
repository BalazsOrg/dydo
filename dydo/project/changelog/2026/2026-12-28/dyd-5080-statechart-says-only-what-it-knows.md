---
area: project
type: changelog
date: 2026-12-28
---

# DYD-5080, DYD-5082 - A statechart says only what it knows

## Summary

Two sentences told a reader something untrue. They are now made from what was observed.

- **What a step changes** (DYD-5082, DYD-5138). A step that changes two regions together only sometimes was said to do so always. The
  report now names every change it was seen to make: "can change A and B at the same time. It can also change just B or no region."
- **Which states break a rule, above 500 states** (DYD-5080, DYD-5137, DYD-5140). The chart then draws only the bug paths, and few of
  their states are known to pass: those before the end of an invariant's own path, those nearer to the start than its break where no
  constraint cuts the search, and for a deadlock those with a step out of them. The legend says
  "in some cases" where another state behind the mark has passed, and "in at least one case" where that is not known. The report says when
  a state may break a rule that the chart does not mark there. Step notes on such a chart speak of "these paths".

Marks, arrows and numbered paths are as before, and so is the legend of a whole model.

## Files Changed

- `skills/engineering/statechart/scripts/passes/step-notes.ts` and `path-evidence.ts` (new), `pipeline.ts`, `test/wording.test.ts` (new)
- `skills/engineering/statechart/SKILL.md`, `PROVENANCE.md`
- the recorded reports of `LoginGuarded`, `LoginParallel`, `MediaPlayer`, `MediaPlayerFixed`, `MediaPlayerProps`, `TwoPhase` and
  `TwoPhaseFixed`, in their step notes only
- `Resources/Statechart/payload.json` and `payload.items.props`, which gain the two new files
