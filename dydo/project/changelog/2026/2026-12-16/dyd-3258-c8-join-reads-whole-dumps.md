---
area: project
type: changelog
date: 2026-12-16
---

# DYD-3258 - The c8 join reads only whole V8 dumps

## Summary

A c8 campaign could fail with `Unterminated string in JSON at position 65536`
([DYD-3258](https://linear.app/bodnar-balazs/issue/DYD-3258)). c8's own runner, through
foreground-child 3.3.1, starts a watchdog process beside the test command. That process inherits
`NODE_V8_COVERAGE`, so it writes a V8 dump of about 89 KB into the directory the join reads, and
nothing waits for it. If the test command exits first, c8 kills the watchdog. A kill in the middle
of the write leaves the dump cut at a page-cache boundary such as 65,536 bytes. c8 skips a dump it
cannot parse, but the join reads every dump.

- `javascript_coverage.cjs` now runs the test command itself with `NODE_V8_COVERAGE` set and waits
  for it. Then it runs `c8 report` over the dumps. No process the campaign does not wait for
  writes a dump.
- The suite verdict rules are unchanged: a failing test command exits 1, and a `c8 report` failure
  after passing tests exits 2.
- `tests/test_c8_campaign_dumps.py` checks that every dump a campaign joins comes from its test
  command's own processes, with one dump over 64 KiB.
