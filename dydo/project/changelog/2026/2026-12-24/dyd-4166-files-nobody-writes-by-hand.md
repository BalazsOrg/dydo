---
area: project
type: changelog
date: 2026-12-24
---

# DYD-4166 - Two tool-written files are outside the token limit

## Summary

The token limit no longer judges the viewer's pnpm lockfile and the workflow diagram. pnpm writes the
first and the Excalidraw app saves the second, so nobody can split them. Both are over 5,000 tokens and
changed since `master`, so the 4.0.0 landing would have failed on them. Every changed file that
`tools/changed-file-sizes.ignore` does not list is still judged.

## Files Changed

- `tools/changed-file-sizes.ignore` and this entry
