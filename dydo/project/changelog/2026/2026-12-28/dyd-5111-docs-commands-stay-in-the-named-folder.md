---
area: project
type: changelog
date: 2026-12-28
---

# DYD-5111 - dydo fix, index and graph stay in the folder dydo.json names

## Summary

When the docs folder that `structure.root` in `dydo.json` names was missing, or had no `index.md`, these commands turned to a
`docs/` folder that nobody had named. `dydo fix` renamed files and rewrote links there, `dydo index` replaced its `index.md`, and
`dydo graph` answered from it.

They now name what is missing, change nothing and exit `2`. When only the `index.md` is missing, `dydo index` writes it into the
named folder. A folder or file given by hand to `dydo index`, and a file given by hand to `dydo fix`, are still used. Without a
`dydo.json`, or when it names no root and there is no `dydo/` folder, `docs/` is still the docs folder.

## Upgrade steps

None. A project whose named folder has no index needs `dydo index` once.

## Files Changed

- `Services/DocsFolder.cs`, `Commands/FixCommand.cs`, `IndexCommand.cs`, `GraphCommand.cs` and `CheckCommand.cs`
- `DynaDocs.Tests/Docs/NamedDocsFolderTests.cs` (new)
- Both copies of `dydo-commands-core.md`
