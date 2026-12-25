---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4341 - dydo init never loses a file's text

## Summary

`dydo init` and `dydo init --join` could lose what a user wrote, and still exit 0. 3.6.0 does the same.

- **`CLAUDE.md`.** Where `AGENTS.md` was a link to `CLAUDE.md`, init compared the file with itself, took it for a
  copy and deleted it, the only real file. It now deletes `CLAUDE.md` only while `AGENTS.md` is a file of its own.
  Two files that differ only in bytes that are not UTF-8 no longer pass for the same text, and a `CLAUDE.md` that
  links to nothing no longer stops init half-way.
- **Host settings (DYD-4346).** Init replaced a `.claude/settings.local.json` or `.codex/hooks.json` it could not
  read, such as one with a comment or a trailing comma, with its own. It now stops before it writes anything and
  names the file, as it did for `.claude/settings.json`. A settings file that is not UTF-8 stops it too.
- **`.codex/rules/dydo.rules`.** Dydo still rewrites this file. Text no dydo release wrote is first copied to
  `dydo.rules.bak` beside it, and init says so.
- **`.gitignore`.** Init adds its lines after the user's bytes instead of rewriting the file, which spoiled
  text that was not UTF-8.

## Upgrade steps

If `dydo init` now refuses a settings file, make it strict JSON in UTF-8 (no comments, no trailing commas) and
run the command again.

## Files Changed

- `Commands/InitCommand.cs`, split into `InitCommand.Claude.cs`, `InitCommand.Codex.cs`,
  `InitCommand.CodexConfig.cs` and `InitCommand.Hooks.cs`
- `Serialization/StoredText.cs`, `Serialization/JsonText.cs`
- `Services/ConfigService.cs`, `Services/ClaudeGuardWiring.cs`
- `DynaDocs.Tests/Integration/Setup/InitKeepsFilesTests.cs`, and `DynaDocs.Tests/coverage/dotnet-platforms.json`,
  which has hosted Windows run its link tests
- `dydo/reference/dydo-commands-core.md`, `dydo/reference/configuration.md` and this entry
