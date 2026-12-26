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
A runner whose modules are not all there says so and exits 2.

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
   under the old name; without a `gap_check.py`, skip this step. The rename is one change: the runner,
   its manifest and everything that names them must agree, so a part of it alone stops the checks from
   running. Show the user the whole change and get one OK for it. Without that OK change nothing and
   list the rename as pending. The old name keeps working, because `dydo code-check` and
   `dydo gap-check` both run whatever file `testing.runner` in `dydo.json` names.
   - **Check the size first.** The token limit counts a renamed file as changed. When the runner is over
     the project's limit (5,000 tokens unless `dydo.json` says otherwise, counted as bytes ÷ 4) and the
     limit's ignore file does not list it, the plain rename fails `dydo token-limit`. The user then
     chooses: keep the old name, which finishes this step, or rename the file and split it into modules
     under the limit, keeping the project's edits. dydo's own split runner, below, is one way to do that.
     A project that splits its runner also ignores `__pycache__/` beside it.
   - **Record today's result.** Run the project's usual check command, and keep its output and exit code.
   - **Rename both files.** First make sure the runner and its manifest are committed, so that Git can
     restore them. Then `git mv` the project's `gap_check.py` to `code_check.py` and the `gap_check.json`
     beside it to `code_check.json`: the runner reads the manifest that carries its own name. Keep the
     project's file and its edits. dydo's own `gap_check.py` now only forwards to a split runner, so
     copying it over the project's would lose the project's runner.
   - **Change every live reference:** CI workflows, scripts that run or import the file, ignore lists,
     tool configuration and docs. Leave historical records as they are.
   - **Change `testing.runner`** in `dydo.json` to the new path. The guard protects that file, so give the
     user the line and wait until they have edited it. A project that runs its file directly, with no
     `testing.runner`, has no line to change.
   - **Check it.** The same command under the new name gives the recorded result. All of these changes
     belong in one commit. If the result differs, find what still names the old file, or put both names
     back.

   Moving to dydo's own split runner is optional, and a separate change after the rename is committed.
   From `dydo/reference/code-check-example/` in the dydo repository at the new tag, copy the four Python
   files into the folder of the project's runner. Its `code_check.py` replaces the project's, so carry the
   project's edits over from Git. Keep the project's own `code_check.json`; the example's is a template.
   If the folder already has a `.gitignore`, add the line `__pycache__/` to it; otherwise copy the
   example's. Then run the same check again: it gives the recorded result.

## Files Changed

- `DynaDocs.Tests/coverage/code_check.py`, `code_check_manifest.py`, `code_check_memory.py`,
  `code_check_rows.py`, `code_check.json` (was `gap_check.json`), `gap_check.py`,
  `sync_testing_example.py`, `gate_inventory.py` and `release_static.py`
- `DynaDocs.Tests/coverage/tests/`: `test_runner_old_name.py` and
  `test_runner_start.py` (new), `facade_fixture.py`, `test_adapter_main.py`,
  `test_facade_grammar.py`, `test_facade_suite_verdict.py`, `test_gates_inventory.py`,
  `test_isolated_runner.py`, `test_release_gates.py` and `test_shipped_manifest.py`
- `.github/workflows/ci.yml` and `release.yml`; `.github/actions/`: `changed-static`, `dotnet-tests`,
  `python-tests` and `safe-delete-windows`
- `dydo/reference/code-check-example/` (was `gap-check.example.py` and `gap-check.example.json`)
- `dydo/guides/`: `adding-a-command.md`, `testing-facade.md`, `testing-measurements.md` and
  `testing-strategy.md`; `dydo/reference/`: `configuration.md`, `coverage-tools-platforms.md` and
  `coverage-tools-running.md`
- `skills/engineering/tdd/resources/worked-example.md` and `skills/productivity/update-dydo/SKILL.md`
