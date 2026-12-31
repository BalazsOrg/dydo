---
area: project
type: changelog
date: 2026-12-16
---

# DYD-3245 - `dydo test` passes through to dytest

## Summary

Balazs asked on 2026-12-16 for the plumbing to exist before DYTEST is wired in, so that adding it
later is a plug-in ([DYD-3245](https://linear.app/bodnar-balazs/issue/DYD-3245)):

- `dydo test [args]` runs `dytest run [args]`, `dydo test gate [args]` runs `dytest gate [args]`
  and `dydo test dashboard [args]` runs `dytest dashboard [args]`. Every argument, `--help`
  included, belongs to dytest. stdout, stderr and the exit code pass through unchanged.
- With no runnable `dytest` on PATH, each prints one line naming where DYTEST comes from and
  exits `2`. There is no fallback runner and no gate configuration, and nothing requires DYTEST.
- `dydo help`, shell completion and the command reference list it, and the guard's worker lane
  allows it, as it allows `gap-check`. Linux only.

DYTEST stays inactive as dydo's test engine until
[DYD-1071](https://linear.app/bodnar-balazs/issue/DYD-1071) declares it ready.
