---
area: general
type: changelog
date: 2026-12-23
---

# dydo 4.0.0 - Work that earlier versions could lose

## Summary

Earlier versions lost work in the cases below, and mostly said nothing. These are cured. If one of them may have happened to
you, the entry says where to look. [What 4.0.0 can still lose](#what-400-can-still-lose) is at the end.

- **Two writers.** Joining could undo an adoption, or adoption could drop a newly added host.
  Init and join now recheck the project config, ignore file and host settings before the first
  write. Adoption rechecks the config. If dydo reports a change, review the named file and
  retry. An edit between the last check and a write can still be lost.
- **Hook settings.** Init and `--join` used to drop settings such as `timeout` when refreshing
  a dydo hook. They keep those fields now. Check the file's Git history for lost settings.
- **`dydo init` and a linked `CLAUDE.md`.** Where `AGENTS.md` was a link to `CLAUDE.md`,
  `dydo init claude` deleted `CLAUDE.md`, the only real file. It now keeps your text.
- **`dydo init` and a slip in a settings file.** It replaced a `.claude/settings.local.json` or
  `.codex/hooks.json` that wasn't valid JSON with its own, and your rules and hooks were gone. It now
  stops, says which file, and leaves it alone. If an agent asks for things you had already allowed or
  forbidden, look at that file: Git doesn't keep `settings.local.json`.
- **Files that aren't UTF-8.** `dydo fix` turned the accented letters of a page in an older encoding,
  such as Windows-1250, into `�` when it converted a `[[link]]` in it. `dydo init` did the same to a
  `.gitignore`. Now `dydo fix` leaves such a page as it was, names it and ends with an error: save it as
  UTF-8 and run it again. `dydo init` adds its own lines and leaves yours alone. To find old damage,
  search your files for `�`.
- **`dydo init codex` and your Codex files.** It could write its settings into the middle of a list or text
  that runs over several lines in `.codex/config.toml`, and the file could stop working. It now finds the
  right place, or stops and changes nothing. Rules you added to `.codex/rules/dydo.rules` were
  overwritten. They still leave that file, but dydo first copies it to `dydo.rules.bak` and says so.
- **Claude settings.** When `settings.json` and `settings.local.json` pointed to the same file,
  join could remove the hook or copy local permissions into the shared file. Init and join now
  ask you to separate the files. Check the committed file for local permissions already copied.
- **Codex settings.** Put project rules in a separate file such as `.codex/rules/project.rules`.
  Init respects the old `max_threads` limit when the new key is absent. It can add `[features]`
  after a subtable such as `[features.example]`. If it cannot edit valid TOML, it explains
  how to write the `[features]` table.
- **Your skills.** The copy commands list conflicts before extracting anything, even for
  uncommitted files. On conflict, the updater is in `dydo-skills.tar`. It keeps a colliding
  skill folder together, lists edited tests it keeps and skips tests in excluded folders.
  It defers activation if joining would recreate a deliberately missing `AGENTS.md`.
- **`dydo clean` and a branch with nothing left to merge.** It deleted the branch and kept none of its
  commits, even when nothing else held them. `dydo archive clean` now saves them in the archive first.
- **`dydo clean` and a default branch you no longer fetch.** If Git was set to fetch only other branches, and
  origin's default branch was rewritten, it could take a branch for merged and lose its commits.
  `dydo archive clean` keeps every branch under such a setting, really merged ones too, and says why.
- **`dydo clean` and another repository in a worktree's old place.** If you moved a worktree by hand and put a
  separate clone where it had been, `dydo clean` could delete that clone, with commits that existed nowhere
  else. `dydo archive clean` looks again before it removes a folder, and skips one that isn't that worktree.
  Still, don't run it while something else writes into the same worktree: work saved in the last moments can
  be lost.
- **`dydo clean` and rewritten history.** After a `git replace`, or with a line in `.git/info/grafts`, it could take a commit that was
  never pushed for merged and delete it. `dydo archive clean` reads the commits as they were written.
- **`dydo clean` and files Git ignores.** It dropped them without a word, such as a `.env` or a local
  config beside your own source. Only those under `dydo/agents/` were kept. `dydo archive clean` saves
  each file that Git ignores one by one, and says what it leaves out. The next section has the list.
- **`dydo clean` and work Git calls unchanged.** Three kinds of work went without a word: an edited file outside a sparse checkout,
  what a clean filter leaves out of a file, such as the outputs of a notebook under nbstripout, and the changes that a paused
  `git rebase --autostash` or `git am` holds in a submodule or clone inside the worktree. `dydo archive clean` compares the
  bytes, archives what Git would not write again, and keeps the worktree where such work sits in a repository inside it.

## What 4.0.0 can still lose

**`dydo archive clean` leaves these out on purpose,** and they go with the worktree:

- folders that Git ignores as a whole, and ignored links
- what a submodule ignores, its `.env` included
- a clone whose remotes hold its commits, with everything Git ignores in it. Only the clone's folder is named

The warning names them as `NOT KEPT`, in a dry run too. Build folders (`bin`, `obj`, `node_modules`, `.vs`) are only summed up on the
worktree's own line.

**These rare losses are faults,** still open in 4.0.0:

- Ignored files in a folder that took the place of a tracked file of the same name, while that change isn't staged. Nothing names them.
- On Linux, unpushed work in a clone below a folder whose name isn't valid UTF-8. The warning shows a garbled name.
- In a submodule or clone, a tag with a message that was never pushed, on a commit that was.
- In a submodule or clone, a Git LFS file whose commit was pushed without the file, as with `git push --no-verify`.

**So run `dydo archive clean --dry-run <worktree>` first,** and copy out what you need. `dydo archive worktree <path>` keeps every
file, but it refuses a worktree with a submodule or clone set up inside.

## Related

- [What changed in 4.0.0](./dydo-4-0-0-what-changed.md)
- [4.0.0 upgrade notes](./dydo-4-0-0-captains-and-one-way-of-working.md)
