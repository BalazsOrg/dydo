---
area: project
type: changelog
date: 2026-12-17
---

# DYD-3270 - Locked restores pass the install nudge, with a temp store too

## Summary

The install nudge no longer refuses a locked restore of dependencies the repository already pins
([DYD-3270](https://linear.app/bodnar-balazs/issue/DYD-3270)). The install pattern is unchanged.
Before it, an end-anchored allow-list lets through a command that is exactly one of these forms,
followed only by redirections:

- `pnpm [-C <path>] install --frozen-lockfile [--store-dir <path> | --store-dir=<path>]`
- `npm ci [--cache <path> | --cache=<path>]`
- `dotnet restore [<path>]`

A path is one token: unquoted with no blank, or a single- or double-quoted string. Anything else on
the line, such as a package or another flag, leaves the command to the nudge.

The nudge also warns in three more cases:

- `npm ci` or `dotnet restore` with a further argument, such as `npm ci left-pad`;
- a `pnpm`, `npm`, `yarn` or `bun` command with a quote and an install verb, such as
  `pnpm --store-dir "/tmp/my store" add left-pad` or `pnpm install 'left-pad'`
  ([DYD-3277](https://linear.app/bodnar-balazs/issue/DYD-3277)). This is deliberately strict:
  any quoted argument outside the allow-list, even an option's, makes an install warn once;
- a pip restore (`pip install -r <file>`), as before. The hook can't read the requirements file,
  so it can't tell a committed lock from a freshly written file naming a new package.

New projects get this through the default nudge. A project's `dydo.json` keeps the copy it was
written with, and this repository's `dydo.json` is human-owned, so its copy changes only when the
user updates it.
