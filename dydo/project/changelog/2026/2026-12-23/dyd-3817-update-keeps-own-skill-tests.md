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

It now removes a test file only when its text equals a version some dydo release held at the same
path, line endings aside. A file at such a path with other text stays: the updater reports it and
asks ([DYD-3839](https://linear.app/bodnar-balazs/issue/DYD-3839)). Every other test file under
`skills/` stays too. This replaces the "edited or not" removal of
[DYD-968](../2026-11-10/dyd-968-skill-tests-stay-upstream.md), whose drafted upgrade step is
corrected to match.

On a scratch 3.6.0 project with 391 tracked test files, the old rule removed 390, five of them the
project's own or changed by it. The new rule removes the 385 unchanged copies and keeps the other six.

## Files Changed

- `skills/productivity/update-dydo/SKILL.md`, the DYD-968 entry's draft and this entry
