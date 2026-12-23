---
area: project
type: changelog
date: 2026-12-23
---

# DYD-1146 - `dydo usage` shows which provider has quota left

## Summary

Balazs asked on 2026-12-22 for a command that reports the usage left at each provider
([DYD-1146](https://linear.app/bodnar-balazs/issue/DYD-1146), spec R14,
[DR 065](../../../decisions/065-review-placement-and-the-merge-review-cut.md) section 8):

- `dydo usage` lists each provider with whether it has room now, or what is known of when it is back, and each
  account's quota windows and resets under it. `--json` prints the same as one object.
- It reads through the local CLIProxyAPI, with the reading logic of LC's `prioritise.py` (LC-1421's
  `-1` sentinel included). What is not reported is said to be, never filled in.
- Balazs approved on 2026-12-23 that it reads the proxy's management key, for the two calls that
  report usage only.
- `dydo help`, shell completion and the command reference list it, and the guard's worker lane
  allows it. See [dydo usage](../../../../reference/dydo-commands-utilities.md#dydo-usage).

It does not show when a subscription ends.
