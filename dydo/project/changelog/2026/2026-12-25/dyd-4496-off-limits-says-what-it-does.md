---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4496 - Off-limits says what it does

## Summary

The pages said that an off-limits pattern blocks every operation. The guard refuses a file tool, or a shell
command it knows, that names the file. A search of the folder around it, such as `grep -r KEY .`, passes and
can print what is in it, and so does a command the guard has no rule for, such as `sort .env`. That is so in
3.6.0 as well. The pages and the shipped `files-off-limits.md` now say so, and that off-limits does not keep
a secret safe. They also say that a pattern with a folder holds only for a path written from the project root
or in full, and which inline interpreter spellings are refused. For protected paths they now say the same: a
command the guard has no rule for, such as `git rm` or `sort -o`, passes even when it changes the file (DYD-4781).

The guard itself is unchanged.

## Upgrade steps

For the 4.0.0 release entry.

1. **Check where your secrets are.** If the project lists a file in `dydo/files-off-limits.md` to keep its
   content from agents, tell the user that a search of its folder, or a command the guard has no rule
   for, can print it. Moving it out of the folders agents can read is the user's decision.

## Files Changed

- `Scaffold/dydo/files-off-limits.md`, and the same text in `dydo/files-off-limits.md`, which is the user's edit
- `dydo/understand/`: `guard-system-paths.md` and `architecture.md`; `dydo/glossary-guard.md`
- `dydo/reference/`: `dydo-commands-core.md`, also under `Scaffold/`, and `configuration.md`
- `Commands/GuardCommand.cs` (a comment) and `DynaDocs.Tests/Integration/GuardCli/GuardArgumentModeTests.cs` (a tag)
