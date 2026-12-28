---
area: project
type: changelog
date: 2026-12-28
---

# DYD-5080, DYD-5082 - A statechart says only what it knows

## Summary

Two sentences told a reader something untrue.

- **A step that changes two regions together only sometimes** was said to do so always. The report now says "can change A and B at the
  same time. It can also change just B." (DYD-5082)
- **Above 500 states the chart draws only the bug paths,** and TLC names only the state where each path ends. A group with one such state
  was said to break the rule "in some cases", even when it breaks it in all. With more than one path the legend now says "in at least one
  case", and the report says that the other states on these paths can break a rule too. (DYD-5080)

Charts of a whole model are as before.

## Files Changed

- `skills/engineering/statechart/scripts/passes/wording.ts` (new), `pipeline.ts`, `test/wording.test.ts` (new)
- `skills/engineering/statechart/SKILL.md`, `PROVENANCE.md`
- the recorded reports of `LoginGuarded`, `LoginParallel`, `MediaPlayer`, `MediaPlayerFixed` and `MediaPlayerProps`, in those sentences only
- `Resources/Statechart/payload.json` and `payload.items.props`, which gain the new file
