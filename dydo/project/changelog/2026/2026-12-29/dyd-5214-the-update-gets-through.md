---
area: project
type: changelog
date: 2026-12-29
---

# DYD-5214 - The update gets through as written

## Summary

- **The token limit passes over what dydo ships.** Four of dydo's own skill files are over the limit, so a project's first pull request
  after an update was refused for files it had only copied. `dydo pr-ready` and `dydo token-limit` now know the files of
  `skills/`, `third-party-notices/` and `setup-skills.mjs` by their content. One that a project holds as dydo ships it needs no
  entry in `token-limit.ignore`. Once the project edits it, it counts. (DYD-4364)
- **`/update-dydo` decides more by itself.** Where a safe way exists, it takes it and says so: it keeps the project's edited text, files,
  folders and settings. It asks only about protected files, changed hooks, the project's own files over the token limit and anything outside the
  project. In Linear it adds missing labels and Projects by itself, and asks before it renames, deletes or moves anything.
- **It never exempts a project's own file from the token limit by itself.** It first takes back what the update need not change. It shows
  the rest once, together with the protected files, each with its size and a proposed answer: split it later or exempt it. An
  open answer no longer holds up the update, only its pull request. The entry goes into the ignore file the project configured.
  (DYD-3814, DYD-5269, DYD-5271)
- **It recognises dydo's own text from between two releases,** and no longer takes such a page for the project's.
- **Links survive the update.** The 4.0.0 upgrade steps name the new target for each page that is gone, and two shipped pages no longer
  link a heading that a project's own version of a page may lack.
- **A `dydo init` that stopped partway can run again** and finishes. `dydo.json` is written last. (DYD-4360)
- **It leaves deleted files deleted.** Its check of modes and contents covers the files the update wrote and those the project never
  edited. What the project deleted, or what is left to the user, is listed and not put back. (DYD-3813)
- **It compares only what the Linear standard holds:** statuses and the four label groups. The standard has had no colours, ticket templates or
  Project statuses since 4.0.0. Getting Started says the same, and names the Scope group. (DYD-4477)
- **`setup-skills.mjs` says why it stops** when local files kept the folder of a removed skill, names all such folders at once and
  says what to do. It still links nothing until they are gone. (DYD-4832)
- **The addresses name `BalazsOrg/dydo`,** where the releases come from. (DYD-4484)

[dydo pr-ready](../../../../reference/dydo-commands-pr-ready.md#dydo-pr-ready) has the rule of the token limit.

## Files Changed

- `Services/ShippedFiles.cs` and `ShippedFiles.targets` (new), `Services/TokenLimitGate.cs`, `DynaDocs.csproj` and `.gitattributes`
- `setup-skills.mjs`, with its pins in `Resources/Statechart/`
- `Commands/InitCommand.cs` and `DynaDocs.Tests/Integration/Setup/InitScaffoldTests.cs`
- `skills/productivity/update-dydo/SKILL.md` and `resources/what-to-compare.md` (new, moved out of it), `dydo/guides/getting-started.md` and the reference pages of `pr-ready`, with the `Scaffold/` copy
- `dydo/project/changelog/2026/2026-12-23/dydo-4-0-0-captains-and-one-way-of-working.md`: the upgrade step on large files
- `README.md`, `npm/` and both copies of `about-dynadocs.md` and `dydo-commands-core.md`: the address
- `DynaDocs.Tests/Integration/TokenLimitShippedFilesTests.cs` (new) and `DynaDocs.Tests/coverage/tests/setup-skills.test.cjs`
