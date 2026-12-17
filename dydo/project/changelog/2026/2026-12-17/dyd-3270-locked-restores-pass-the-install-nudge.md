---
area: project
type: changelog
date: 2026-12-17
---

# DYD-3270 - Locked restores pass the install nudge, with a temp store too

## Summary

The install nudge no longer refuses a locked restore of dependencies the repository already pins
([DYD-3270](https://linear.app/bodnar-balazs/issue/DYD-3270)).

- `pnpm`, `npm`, `yarn` and `bun` read `--store-dir`, `--virtual-store-dir`, `--modules-dir`,
  `--lockfile-dir`, `--cache-dir`, `--cache`, `--cache-folder` and `--modules-folder` as options
  that take a path, written as `--opt path` or `--opt=path`. A frozen restore with a store in a
  temp or worktree folder passes. A package after such a path is warned in either spelling, and
  `pnpm --store-dir <path> add <pkg>` is now warned too. A path may be quoted, spaces included,
  and a quoted package after `install` is warned.
- Adding, upgrading or globally installing a package is still warned.
- A pip restore (`pip install -r <file>`) is still warned. The hook can't read the requirements
  file, so it can't tell a committed lock from a freshly written file naming a new package.

Shipped to new projects through the default nudge. A project's `dydo.json` keeps the copy it was
written with, and this repository's `dydo.json` is human-owned, so its copy changes only when the
user updates it.
