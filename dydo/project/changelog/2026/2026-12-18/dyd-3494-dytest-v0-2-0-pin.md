---
area: project
type: changelog
date: 2026-12-18
---

# DYD-3494 - dydo pins DYTEST v0.2.0

## Summary

Balazs declared DYTEST ready for adoption on 2026-12-18, and dydo now names one DYTEST pin
([DYD-3494](https://linear.app/bodnar-balazs/issue/DYD-3494)):
`git+https://github.com/BalazsOrg/dytest.git@v0.2.0`, the full tag URL that DYTEST's install guide
asks consumers to keep. It is never a branch.

- The `dydo test` not-installed line names the pin and its install step,
  `pipx install --force 'git+https://github.com/BalazsOrg/dytest.git@v0.2.0'`.
- The command reference (repo and Scaffold copies) and both READMEs name the pin.
- dydo stays a pure pass-through. It does not check the installed version.

## Proof

On Linux, with dytest `v0.2.0` (tag commit `97d79a986`) installed in a worktree-local venv,
`dydo test` and `dydo test gate` reached `dytest run` and `dytest gate` on a minimal pytest
fixture project built from the guide's "Configure" section. Exit codes and output passed through.
The rerunnable recipe, with its exits and the daemon teardown, is on the ticket.
