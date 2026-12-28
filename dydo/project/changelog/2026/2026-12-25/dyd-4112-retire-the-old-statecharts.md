---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4112 - The outdated statecharts are gone

## Summary

The 31 charts of the 4.0.0 spec as it stood on 20 November no longer ship in the repository, and the
README no longer offers them as the whole flow. The skills had changed since and the builder that made
the charts is gone. The captain's chart, its model and its properties stay, and
`verification/statechart/run.py` checks them.

The deletion is one commit, so reverting it brings the charts back.

## Files Changed

- Removed: the 31 chart folders under `claims/statechart/`, their property folders and
  `obligations.md` under `verification/statechart/`
- Both statechart READMEs, `controls.json` and `run.py`
- `README.md`, `dydo/understand/control-flow.md`, `dydo/understand/work-model.md`
- `DynaDocs.Tests/coverage/gate_knip.py` and `tests/test_gates_knip_loaders.py`
