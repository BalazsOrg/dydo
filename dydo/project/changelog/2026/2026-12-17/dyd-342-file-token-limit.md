---
area: project
type: changelog
date: 2026-12-17
---

# DYD-342 - The file token limit: an edit-time nudge and a changed-file gate

## Summary

[DR 069](../../../decisions/069-file-token-limit.md) limits every file, tests included, to 5,000
tokens, counted as bytes ÷ 4, and asks for both a nudge and a gate
([DYD-342](https://linear.app/bodnar-balazs/issue/DYD-342)). Until now the repository had only
`tools/changed-file-sizes.sh`, a script for this repository alone.

- `dydo pr-ready` now fails on a file the branch adds or changes, type changes included, that is
  over the limit, against the merge base with `--base` (default `origin/HEAD`). The `pr` skill
  passes the PR's target branch. An unchanged or deleted file is not checked. A target that is
  missing, does not resolve, or shares no history with HEAD makes the tree not ready, with the
  `--base` to pass instead.
- `dydo token-limit` runs the same rule on its own: with `--base` it gates, without it it reports
  the whole tree, advisory. The new `Token limit` workflow runs it on every pull request against
  the PR's target, on the merge ref, and on each push to `master` or a `feature/*` branch against
  what the push changed. It is its own workflow because `ci.yml` and the static-gate adapter are
  themselves over the limit.
- The ignore file (`token-limit.ignore` at the project root by default) skips a file nobody
  writes by hand (path a): an exact path or a generated-directory glob ending in `/**`, under its
  own `#` reason line, which must hold text. An entry without a reason, of another shape, or
  matching no file fails the gate. Authored code has no entry this way: path (b) is its own ticket, a council and Balazs's
  blessing.
- The guard's post-write lane asks, once a written file is past the limit, whether it is still one
  thing and where its seams are. It fires again for that file only after 1,000 tokens more growth,
  and skips agent scratch, git-ignored files and ignored entries. It never blocks.
- `tokenLimit.tokens` and `tokenLimit.ignoreFile` in `dydo.json` set the number and the ignore
  file for an adopting project.
