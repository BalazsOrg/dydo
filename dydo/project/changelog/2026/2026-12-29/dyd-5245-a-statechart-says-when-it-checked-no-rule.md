---
area: project
type: changelog
date: 2026-12-29
---

# DYD-5245 - A statechart says when it checked no rule

## Summary

A rule written in the spec is only checked when the config names it. When the config named none and turned the deadlock check off,
`dydo statechart` still exited 0 with a report of states and steps, which read like a pass. The report now says below its counts
"No rule was checked." and why, and the command repeats it as its last line. When only the deadlock check ran, both say that. Runs
that only draw a chart work as before, and so do their exit codes.

## Files Changed

- `skills/engineering/statechart/scripts/passes/scope.ts` and `test/scope.test.ts` (new), `pipeline.ts`, `statechart.ts`,
  `posix-lifetime.ts`, `test/native-entry.test.ts`
- `skills/engineering/statechart/SKILL.md`, `PROVENANCE.md`
- `Services/Statechart/StatechartRunner.cs`, `DynaDocs.Tests/Statechart/StatechartPublishTests.cs` (new)
- `Resources/Statechart/payload.json` and `payload.items.props`, which gain the new file, and
  `DynaDocs.Tests/coverage/dotnet-platforms.json`
