---
area: reference
type: hub
explains:
  - Program.cs
  - Commands/DydoRootCommand.cs
  - Commands/CliParsing.cs
  - Commands/HelpCommand*.cs
  - Commands/CheckCommand*.cs
  - Commands/GraphCommand*.cs
  - Commands/ValidateCommand*.cs
  - Utils/PathUtils*.cs
  - Utils/ConfigFileLocator.cs
  - Utils/ExitCodes.cs
  - Models/StructureConfig.cs
  - Services/ConfigService*.cs
  - Services/DocsFolder*.cs
  - Services/ValidationService*.cs
  - Commands/MapCommand*.cs
  - Commands/SurveyCommand*.cs
  - Services/Map/**/Linear*.cs
  - Services/Map/**/Map*.cs
  - Services/Map/Contract/**
  - Services/Survey/**
---

# CLI Commands Reference

Complete reference for dydo's local setup, documentation, guard, worktree cleanup, validation, testing, and utility
commands.
Live work is managed in Linear through its official surfaces; no dydo command creates, updates,
polls, or mirrors a Linear object; `dydo map` and `dydo survey` read Linear on demand, and only `dydo map` keeps disposable saved maps. FutureFeatures live in Linear and are promoted by the user; historical repository records remain
durable evidence rather than a second work board.

Commands find the project by walking up to the nearest `dydo.json`; the docs commands stop at a
nested repository of its own. `dydo validate` is another exception
and reads it from the current directory. `dydo check`, `dydo graph` and `dydo validate` take
`--root <dir>` to work on another project: `<dir>` is a directory, or a file inside the project (the
walk starts at its folder). They walk up to the nearest `dydo.json`, read
config and docs from there, print `Root: <project root>`, and exit `2` when `<dir>` does not exist or is in no dydo
project. `dydo help` prints the one-screen summary;
`dydo <command> --help` is the authoritative option list. Write `dydo` once: a call whose first word repeats the name,
or is a path to it, runs nothing and exits `2`.

---

## Setup Commands

[Setup Commands](./dydo-commands-core.md#setup-commands)

### dydo init

[dydo init](./dydo-commands-core.md#dydo-init)

### dydo adopt

[dydo adopt](./dydo-commands-core.md#dydo-adopt)

## Documentation Commands

[Documentation Commands](./dydo-commands-core.md#documentation-commands)

### dydo check

[dydo check](./dydo-commands-core.md#dydo-check)

### dydo fix

[dydo fix](./dydo-commands-core.md#dydo-fix)

### dydo index

[dydo index](./dydo-commands-core.md#dydo-index)

### dydo graph

[dydo graph](./dydo-commands-core.md#dydo-graph)

### dydo graph stats

[dydo graph stats](./dydo-commands-core.md#dydo-graph-stats)

## Guard Command

[Guard Command](./dydo-commands-guard.md#guard-command)

### dydo guard

[dydo guard](./dydo-commands-guard.md#dydo-guard)

### dydo guard lift

[dydo guard lift](./dydo-commands-guard.md#dydo-guard-lift)

## Linear Commands

[Linear Commands](./dydo-commands-linear.md#linear-commands)

### dydo map

[dydo map](./dydo-commands-linear.md#dydo-map)

### dydo survey

[dydo survey](./dydo-commands-linear.md#dydo-survey)

## Mode Command

[Mode Command](./dydo-commands-linear.md#mode-command)

### dydo mode

[dydo mode](./dydo-commands-linear.md#dydo-mode)

## Worktree Commands

[Worktree Commands](./dydo-commands-worktrees.md#worktree-commands)

### dydo archive

[dydo archive](./dydo-commands-worktrees.md#dydo-archive)

### dydo archive branch

[dydo archive branch](./dydo-commands-worktrees.md#dydo-archive-branch)

### dydo archive worktree

[dydo archive worktree](./dydo-commands-worktrees.md#dydo-archive-worktree)

### dydo archive clean

[dydo archive clean](./dydo-commands-archive-clean.md#dydo-archive-clean)

### dydo archive list

[dydo archive list](./dydo-commands-worktrees.md#dydo-archive-list)

### dydo archive restore

[dydo archive restore](./dydo-commands-worktrees.md#dydo-archive-restore)

### dydo clean

[dydo clean](./dydo-commands-archive-clean.md#dydo-clean)

### dydo pr-ready

[dydo pr-ready](./dydo-commands-pr-ready.md#dydo-pr-ready)

### dydo token-limit

[dydo token-limit](./dydo-commands-pr-ready.md#dydo-token-limit)

### dydo merge

[dydo merge](./dydo-commands-delivery.md#dydo-merge), and its route [into the default branch](./dydo-merge-into-master.md)

## Validation Command

[Validation Command](./dydo-commands-utilities.md#validation-command)

### dydo validate

[dydo validate](./dydo-commands-utilities.md#dydo-validate)

## Testing Command

[Testing Command](./dydo-commands-utilities.md#testing-command)

### dydo code-check

[dydo code-check](./dydo-commands-utilities.md#dydo-code-check)

### dydo test

[dydo test](./dydo-commands-utilities.md#dydo-test)

## Utility Commands

[Utility Commands](./dydo-commands-utilities.md#utility-commands)

### dydo statechart

[dydo statechart](./dydo-commands-utilities.md#dydo-statechart)

### dydo statechart resume

[dydo statechart resume](./dydo-commands-utilities.md#dydo-statechart-resume)

### dydo statechart install-skill

[dydo statechart install-skill](./dydo-commands-utilities.md#dydo-statechart-install-skill)

### dydo statechart doctor

[dydo statechart doctor](./dydo-commands-utilities.md#dydo-statechart-doctor)

### dydo usage

[dydo usage](./dydo-commands-utilities.md#dydo-usage)

### dydo completions

[dydo completions](./dydo-commands-utilities.md#dydo-completions)

### dydo version

[dydo version](./dydo-commands-utilities.md#dydo-version)

### dydo help

[dydo help](./dydo-commands-utilities.md#dydo-help)

## Exit Codes

[Exit Codes](./dydo-commands-utilities.md#exit-codes)

## Related

- [DynaDocs](./about-dynadocs.md) - Product boundary and operating model
- [Files Off-Limits](../files-off-limits.md) - The two path tiers `dydo guard` enforces
- [Writing Documentation](./writing-docs.md) - Documentation conventions validated by dydo
