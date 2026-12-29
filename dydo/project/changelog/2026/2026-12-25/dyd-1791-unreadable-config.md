---
area: project
type: changelog
date: 2026-12-25
---

# DYD-1791 - A broken `dydo.json` stops only what it applies to

## Summary

A nested git repository without a `dydo.json` read the enclosing project's. A broken one stopped `check`, `fix`,
`token-limit` and `pr-ready` there, and a good one made `check` and `fix` work on the outer project's docs, and
`fix` rewrite its `dydo.json`. The docs commands now leave a nested repository to itself. `token-limit` and
`pr-ready` name a broken `dydo.json` of another repository in a warning and pass over it. A submodule, a linked
worktree and a docs folder kept as a repository still belong to the project above them, and the guard reads as before.

**This changes a good configuration too, for documents only.** A nested repository no longer takes the outer
project's docs. It still takes its token limit and ignore file.

Also fixed:

- `pr-ready` keeps its `not ready:` lines when `dydo.json` cannot be opened, and `token-limit` and `validate` name the
  file and exit 2 where they ended in a stack trace.
- `archive clean` reads `dydo.json` as every command does: it skips a worktree whose file holds a `null` entry or
  bytes that are not text in its encoding, where it read such a root wrongly and could remove evidence under the real
  one. It reads a committed file in UTF-16 or UTF-32.
- `pr-ready` and `check` find committed gate evidence under a docs folder with a newline in its name.
- Off Windows, `\\?\UNC\` in `structure.root` counts toward the 255 bytes of a name.

[Configuration](../../../../reference/configuration.md#dydojson) has the rules.

## Files Changed

- `Services/ConfigService.cs`, `Services/DocsFolder.cs`, `Services/ArchivePlan.cs`, `Services/PrReadyCheck.cs`,
  `Services/TokenLimitGate.cs`, `Services/TokenLimit.cs`, `Services/ExplainsCheck.cs`,
  `Services/DecisionCitationCheck.cs`, `Rules/OffLimitsRule.cs`
- `Commands/CheckCommand.cs`, `Commands/CheckDocValidator.cs`, `Commands/FixCommand.cs`, `Commands/GraphCommand.cs`,
  `Commands/IndexCommand.cs`, `Commands/PrReadyCommand.cs`, `Commands/TokenLimitCommand.cs`,
  `Commands/ValidateCommand.cs`
- Their tests, `dydo/reference/configuration.md`, `dydo/reference/dydo-commands.md` with its `Scaffold/` copy, and
  this entry
