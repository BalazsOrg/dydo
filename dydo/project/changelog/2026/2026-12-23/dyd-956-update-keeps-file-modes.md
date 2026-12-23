---
area: project
type: changelog
date: 2026-12-23
---

# DYD-956 - An update keeps file modes and proves what it copied

## Summary

The `update-dydo` skill copied files with
`git show <tag>:<path> > <path>`, which drops the executable bit. A rehearsed update from 3.5.1
lost it on 11 statechart files.

- The updater now gives every file dydo ships the mode it has at the release tag, on Linux and
  Windows, and repairs bits an earlier update lost. It ends by comparing modes and contents with the
  tag and reports every mismatch.
- `dydo pr-ready` refused the update's own pull request, because a few files dydo ships are over the
  token limit. The updater now offers to list them in the project's ignore file, with the user's OK.
- The updater follows its own text from the newest release, so a project never runs an old one to
  the end ([DYD-969](https://linear.app/bodnar-balazs/issue/DYD-969)). When it crosses several
  releases it skips a step that fetches an older updater, and a newer release's step wins over an
  older one it contradicts.

Rehearsed on scratch projects built from the v3.6.0 and v3.5.1 tags: 11 mismatches before the
rule, none after it, and the token-limit check passes with the entries in place.

An updater from 3.6.0 or older has none of these rules, so the 4.0.0 release entry must still tell
people to start from the 4.0.0 copy.

## Files Changed

- `skills/productivity/update-dydo/SKILL.md` and this entry
