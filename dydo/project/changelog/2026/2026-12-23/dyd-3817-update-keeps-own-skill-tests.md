---
area: project
type: changelog
date: 2026-12-23
---

# DYD-3817 - An update keeps the project's own skill tests

## Summary

`update-dydo` removes the test files dydo ships with its skills. It took any `test` or `tests` folder
for dydo's when dydo shipped a skill at that path, so a project with its own
`skills/engineering/tdd/` would have lost its tests there without being asked
([DYD-3817](https://linear.app/bodnar-balazs/issue/DYD-3817)).

It now removes only files that a dydo release has held at the same path. Every other test file under
`skills/` stays, including one the project added inside a dydo skill's test folder.

## Files Changed

- `skills/productivity/update-dydo/SKILL.md` and this entry
