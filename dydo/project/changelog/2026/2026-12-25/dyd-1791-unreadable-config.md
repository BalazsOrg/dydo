---
area: project
type: changelog
date: 2026-12-25
---

# DYD-1791 - A broken `dydo.json` stops only what it applies to

## Summary

A nested git repository without a `dydo.json` read the enclosing project's. A broken one stopped `check`, `fix` and
`pr-ready` there, and a good one made `check` and `fix` work on the outer project's docs, and `fix` rewrite its
`dydo.json`. The docs commands and the token-limit gate now stop at the repository they work in. A submodule still
belongs to the project above it, and the guard reads as before.

**This changes a good configuration too.** A nested repository no longer takes the outer project's docs, token limit
or token-limit ignore file.

Also fixed:

- `pr-ready` keeps its `not ready:` lines when `dydo.json` cannot be opened.
- `archive clean` reads `dydo.json` as every command does, so it skips a worktree whose file holds a `null` entry or
  bytes that are not text in its encoding. It read such a root wrongly and could remove evidence under the real one.
- `pr-ready` and `check` find committed gate evidence under a docs folder with a newline in its name.
- Off Windows, `\\?\UNC\` in `structure.root` counts toward the 255 bytes of a name.

[Configuration](../../../../reference/configuration.md#dydojson) has the rules.

## Files Changed

- `Services/ConfigService.cs`, `Services/DocsFolder.cs`, `Services/ArchivePlan.cs`, `Services/PrReadyCheck.cs`,
  `Services/TokenLimitGate.cs`, `Services/ExplainsCheck.cs`, `Rules/OffLimitsRule.cs`
- `Commands/CheckCommand.cs`, `Commands/CheckDocValidator.cs`, `Commands/FixCommand.cs`, `Commands/GraphCommand.cs`,
  `Commands/IndexCommand.cs`, `Commands/PrReadyCommand.cs`
- Their tests, `dydo/reference/configuration.md` and this entry
