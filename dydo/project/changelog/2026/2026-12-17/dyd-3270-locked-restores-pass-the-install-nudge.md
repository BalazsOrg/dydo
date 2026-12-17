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
  that take a path. A frozen restore with a store in a temp or worktree folder passes, and
  `pnpm --store-dir <path> add <pkg>` is now warned.
- `pip install` and `python -m pip install` pass when every argument is an option and one is
  `-r` or `--requirement`, for example `python -m pip install --require-hashes -r requirements.lock --target /tmp/py`.
  A package named beside the file, `-e .`, or an index URL is still warned.
- Adding, upgrading or globally installing a package is still warned.

Shipped to new projects through the default nudge. A project's `dydo.json` keeps the copy it was
written with, and this repository's `dydo.json` is human-owned, so its copy changes only when the
user updates it.
