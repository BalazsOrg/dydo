---
area: project
type: changelog
date: 2026-12-24
---

# DYD-1373 - The check runner is code_check.py, in four files

## Summary

dydo's check runner is now `DynaDocs.Tests/coverage/code_check.py`, with its manifest
`code_check.json`. It was one file of about 12,700 tokens, over the 5,000-token limit for a changed
file, so the rename also split it: `code_check_manifest.py` reads and checks the manifest,
`code_check_rows.py` runs one row, `code_check_memory.py` holds the memory cap, and `code_check.py`
takes the request and publishes the result. The code moved without changing what any gate decides.

The example for other projects is the folder `dydo/reference/code-check-example/`. It is copied
whole, names unchanged; the [facade guide](../../../../guides/testing-facade.md#manifest-and-adaptation)
says how. It replaces `gap-check.example.py` and `gap-check.example.json`.

`DynaDocs.Tests/coverage/gap_check.py` stays through 4.0.0 as a few lines that run `code_check.py`.
`run_tests.py` and `coverage.yml` still use it, because each is over the limit and would need its own
split. [DYD-4146](https://linear.app/bodnar-balazs/issue/DYD-4146) does that and removes the file.

## Upgrade steps

For the 4.0.0 release entry.

### Manual renames

1. **`gap_check.py` becomes `code_check.py`.** Only for a project that keeps its own check runner
   under the old name; without a `gap_check.py`, skip this step. Get the user's OK before each change
   below, and list each one they have not approved as pending. Nothing breaks while it waits:
   `dydo code-check` and `dydo gap-check` both run whatever file `testing.runner` in `dydo.json` names.
   - Rename the project's `gap_check.py` to `code_check.py`, and the `gap_check.json` beside it to
     `code_check.json`, in one commit: the runner reads the manifest that carries its own name. Use
     `git mv`, and keep the project's file and its edits. dydo's own runner is now split into several
     files, and its `gap_check.py` only forwards, so copying dydo's file over the project's would lose
     the project's runner.
   - Change `testing.runner` in `dydo.json` to the new path. The guard protects that file, so show the
     user the line and let them edit it.
   - Change every live reference: CI workflows, scripts that run or import the file, and docs. Leave
     historical records as they are.
   - Check it: `dydo code-check` with the project's usual arguments gives the result it gave before.

   Moving to dydo's split runner is optional: copy `dydo/reference/code-check-example/` from the dydo
   repository at the new tag, and carry the project's own edits over by hand.

## Files Changed

- `DynaDocs.Tests/coverage/code_check.py`, `code_check_manifest.py`, `code_check_memory.py`,
  `code_check_rows.py`, `code_check.json` (was `gap_check.json`), `gap_check.py`,
  `sync_testing_example.py`, `gate_inventory.py` and `release_static.py`
- `DynaDocs.Tests/coverage/tests/`: `test_runner_old_name.py` (new), `facade_fixture.py`, `test_adapter_main.py`,
  `test_facade_grammar.py`, `test_facade_suite_verdict.py`, `test_gates_inventory.py`,
  `test_isolated_runner.py`, `test_release_gates.py` and `test_shipped_manifest.py`
- `.github/workflows/ci.yml` and `release.yml`; `.github/actions/`: `changed-static`, `dotnet-tests`,
  `python-tests` and `safe-delete-windows`
- `dydo/reference/code-check-example/` (was `gap-check.example.py` and `gap-check.example.json`)
- `dydo/guides/`: `adding-a-command.md`, `testing-facade.md`, `testing-measurements.md` and
  `testing-strategy.md`; `dydo/reference/`: `configuration.md`, `coverage-tools-platforms.md` and
  `coverage-tools-running.md`
- `skills/engineering/tdd/resources/worked-example.md` and `skills/productivity/update-dydo/SKILL.md`
