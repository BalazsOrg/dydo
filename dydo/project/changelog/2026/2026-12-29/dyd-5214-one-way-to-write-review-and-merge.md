---
area: project
type: changelog
date: 2026-12-29
---

# DYD-5214 - One way to write, review and merge

## Summary

Places where the skills and guides asked for two opposite things, or for something nobody can do, now say one thing.

- **Who opens the pull request.** A writer whose work is wired into a larger change returns the proved head. Any other writer opens a pull
  request. The officer merges. (DYD-4382)
- **`/pr` gives a command that works without a terminal,** with the title and the target branch. Without the target the pull request
  went to the default branch. (DYD-4476)
- **Proof is not repeated.** The reviewer and the captain accept a run on the same commit, and rerun it only if later changes put it in
  doubt. (DYD-4854)
- **The merge names the pull request's head.** `dydo merge` asks for it. After a clean sync it is a later commit than the reviewed one.
  (DYD-4623, DYD-4708)
- **When GitHub's answer to a merge is lost, look before you run the command again.** Check that the pull request is still open at
  the same head and still targets the branch you meant. The command takes whatever target the pull request has then. After a second lost answer,
  read the branch. "Never retry" stands only for a merge that landed with other parents or files than it should. (DYD-4828, DYD-5279)
- **A check that fails once and then passes** gets one line on the change's ticket. DYTEST has nothing that counts it. (DYD-4383)
- **A verdict that passes keeps the word FAIL out of its first line,** since `dydo merge` reads it as a rejection. (DYD-4708)
- Three sentences in the map of `/verify-dydo` named tests and rules that are gone. (DYD-4708)

## Files Changed

- `skills/roles/officers/ticket-captain/resources/`: `merge.md` and `verdict.md`
- `skills/roles/officers/coordinator/resources/`: `writer-handoff.md` and `click-request.md`
- `skills/engineering/pr/SKILL.md`, and three pages under `skills/engineering/verify-dydo/resources/features/`
- `dydo/guides/working-tree-standard.md` and `testing-strategy.md`, and `dydo/reference/dydo-commands-delivery.md`, with their `Scaffold/` copies
