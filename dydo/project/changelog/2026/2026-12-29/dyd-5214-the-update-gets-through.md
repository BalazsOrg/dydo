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
- **`/update-dydo` says how it ends when a file stays over the limit:** the file is listed with the user's answer. (DYD-3814)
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
- `skills/productivity/update-dydo/SKILL.md`, `dydo/guides/getting-started.md` and the reference pages of `pr-ready`, with the `Scaffold/` copy
- `dydo/project/changelog/2026/2026-12-23/dydo-4-0-0-captains-and-one-way-of-working.md`: the upgrade step on large files
- `README.md`, `npm/` and both copies of `about-dynadocs.md` and `dydo-commands-core.md`: the address
- `DynaDocs.Tests/Integration/TokenLimitShippedFilesTests.cs` (new) and `DynaDocs.Tests/coverage/tests/setup-skills.test.cjs`
