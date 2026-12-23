---
area: project
type: changelog
date: 2026-12-17
---

# DYD-1105 - dydo merge names the inert app suites it ignores

## Summary

`dydo merge` already ignored a queued, zero-run check suite from an app on its in-code inert-app
list (`blacksmith-sh`, DR 061 §5), but said nothing about it. Per the 16 November ruling on
[DYD-1105](https://linear.app/bodnar-balazs/issue/DYD-1105), part (b), no suite is hidden silently now:

- A merge or `--dry-run` that ignores such a suite prints
  `note: ignored inert app blacksmith-sh (queued, no runs)` for each one.
- A checks refusal names each ignored suite too, for example
  `refused: no checks reported on <sha12>; wait for CI, or this repo runs no CI for PRs into <target>; ignored inert app blacksmith-sh (queued, no runs)`.

When the exception applies is unchanged, and so is the list.
