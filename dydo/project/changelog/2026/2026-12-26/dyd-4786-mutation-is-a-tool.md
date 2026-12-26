---
area: project
type: changelog
date: 2026-12-26
---

# DYD-4786 - Mutation testing is a tool, not a gate

## Summary

The coordinator skill held a landing until a mutation check was clean, although nothing in dydo could run that
check for every language. Mutation testing is now optional everywhere. When somebody runs it, a reviewer looks at
the faults no test noticed. Only a real fault found that way becomes a Bug.

[DR 068](../../../decisions/068-gate-set-mutation-over-coverage-changed-files-only.md#amendment-2026-12-26---mutation-testing-is-a-tool)
has the amendment.

## Files Changed

- `skills/roles/officers/coordinator/`: `SKILL.md` and `resources/survivors.md`
- `skills/roles/officers/ticket-captain/resources/verdict.md`
- `dydo/guides/testing-strategy.md` and its `Scaffold/` copy, `dydo/guides/testing-facade.md`
- `dydo/reference/coverage-tools-running.md`
- `dydo/project/decisions/068-gate-set-mutation-over-coverage-changed-files-only.md`
