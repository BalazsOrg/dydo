---
area: project
type: changelog
date: 2026-12-28
---

# DYD-5061, DYD-5001, DYD-5068, DYD-5015 - dydo check passes over less, and its report stays together

## Summary

- **A docs folder without an index is an error.** When the folder that `structure.root` in `dydo.json` names had no `index.md`,
  `dydo check` read another `docs/` folder instead, or none, and could say "All checks passed". It now names the missing file and
  exits `1`. A project without a `dydo.json` still has its `docs/` folder checked.
- **A folder name is read whole.** `check` dropped what stood after a folder's last dot, so `1. Getting Started` and `api.V2_Draft`
  passed. Both are errors now. A suggestion for the name is given only when it would pass itself.
- **The heading "ERRORS:" is on stdout,** with the files and lines under it. It was on stderr, so a saved report had it in another place.
- **The guide of the example `code-check` runner** says to ignore the results folder before the first run, which otherwise makes the
  next run count the checkout as changed. It also says what Ctrl+C does through `dydo code-check` and with the runner alone.

## Upgrade steps

`dydo check` can fail after the update where it passed before. Add the `index.md` it names, or rename the folder.

## Files Changed

- `Commands/CheckCommand.cs`, `Services/DocsFolder.cs`, `Rules/NamingRule.cs`, `Utils/PathUtils.cs`, `Utils/ConsoleOutput.cs`
- `DynaDocs.Tests/Docs/CheckCommandTests.cs`, `CheckDocumentTests.cs` and `DynaDocs.Tests/coverage/tests/test_runner_start.py`
- `dydo/guides/testing-facade.md`, both copies of `dydo-commands-core.md` and `dydo-commands-utilities.md`
