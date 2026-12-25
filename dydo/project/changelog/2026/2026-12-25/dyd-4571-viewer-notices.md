---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4571 - The viewer's notices name what is in it

## Summary

The notice for elkjs, which lays out the `dydo map`, named the wrong copyright holder. It now names Kiel
University and others, as elkjs's own files do. It also names the libraries compiled into elkjs's worker,
which had no notice: the Eclipse Layout Kernel, the Eclipse Modeling Framework, Xtext, Guava, GWT and the
Xerces regular expressions. The texts of the Eclipse Public License 2.0 and the Apache License 2.0 are
beside it.

The notice for d3 gave one licence and one span of years for nine modules. `d3-ease` is under the BSD
3-Clause License and also names Robert Penner; the other modules' years are their own.

Every licence text and holder comes from the files of the bundled versions.

## Upgrade steps

None.

## Files Changed

- `third-party-notices/` and `npm/third-party-notices/`: `README.md`, `classcat.md`, `d3.md`, `elkjs.md`, and
  the new `apache-2.0.md` and `epl-2.0.md`
