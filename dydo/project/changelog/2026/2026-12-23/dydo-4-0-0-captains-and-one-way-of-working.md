---
area: general
type: changelog
date: 2026-12-23
---

# dydo 4.0.0 - One captain per ticket, new skills and a checked updater

## Summary

**Check .NET before you update dydo with `dotnet tool`.** `dotnet --list-runtimes` must list
`Microsoft.NETCore.App` 10.0.16 or a later 10.x. Without it the update reports success, but dydo can't
start, and Claude Code then lets every call through: no running session has a guard. See step 1.

In 4.0.0 every agent that holds a ticket is that ticket's captain. The separate crew skills, such as
`code-writer` and `reviewer`, are gone, and their work is described in skills any captain can use. One
command, `dydo archive`, removes branches and worktrees and keeps a copy. dydo no longer comes from npm.

Most of the upgrade runs by itself. It keeps what you wrote, and asks before it removes or replaces any
of it. These parts are yours: update dydo on every machine, trust the changed Codex hooks, list the
models your agents may use, and approve a few changes in Linear and `dydo.json`.

[What changed](./dydo-4-0-0-what-changed.md) tells you what is different afterwards. Read
[what the guard still misses](./dydo-4-0-0-what-changed.md#what-the-guard-still-misses) before you rely
on it.

## Upgrade steps

1. **Before the update, check .NET, then install the new dydo.** Until you have it, don't run
   `dydo clean`: it can lose commits, as the end of this step explains.
   - **First run `dotnet --list-runtimes`.** If `Microsoft.NETCore.App` 10.0.16 or a later 10.x isn't
     there, install it before anything else. SDK 10.0.405 brings it. If you updated without it, every
     `dydo` command ends with exit code 150 and Claude Code runs without the guard until you install it.
   - Run `dotnet tool install -g dydo`. If `dotnet tool list -g` already lists dydo, run
     `dotnet tool update -g dydo` instead. Both need the .NET 10 SDK. Run them outside your project,
     because a `global.json` there can stop them.
   - Without the SDK, take the archive for your platform from the GitHub release and put `dydo` on
     `PATH`. It needs no .NET, so the check above doesn't apply.
   - Open a new shell. `which -a dydo` (Windows: `where.exe dydo`) must list the new copy. Only then, if
     `npm ls -g dydo` lists an old one, run `npm uninstall -g dydo`: without any copy there is no guard.
   - Check that `dydo version` prints 4.0.0.

   Change any script or CI job that installs dydo from npm the same way.

   The new dydo is stricter at once, in every project on the machine. So before agents work again, run
   these two in each project:
   - `dydo validate`. The new guard refuses every call an agent makes, even reading a file, while
     `dydo.json` isn't valid JSON or UTF-8, or holds `null` where dydo expects a value. Agents can't
     repair the file, so correct the errors it names yourself.
   - `git ls-files dydo/project/changelog`. While it lists a file that isn't a Markdown page, such as a
     picture or a log, the guard refuses every `gh pr create`, saying "This PR would not match the
     branch in your tree". Move such files elsewhere and commit that, now or in step 6.

   **Why no `dydo clean` before 4.0.0:** in 3.5 and 3.6 it can delete a branch whose commits exist nowhere
   else, such as a reverted experiment or the single commits of a squash-merged branch. Tell your agents
   too, because the old rules have them run it after a merge. Until Git cleans up,
   `git fsck --lost-found` may still find lost commits.
2. **Before the update, start from the 4.0.0 updater.** Open
   `skills/productivity/update-dydo/SKILL.md` from the `v4.0.0` tag, in a clone of dydo's repository
   outside your project. Follow that copy from its step 1, in your own top-level session. Leave your
   project's copy in place for the merge. If an older updater brought you here, stop before it merges
   and start with the 4.0.0 copy. A project on 3.4.1 or older has no updater and no `dydoVersion`. It
   starts here too.

   The new updater doesn't copy the tests dydo keeps for its own skills. It removes the unchanged copies
   an older update brought in, and lists them. A copy your project changed stays until you decide, and
   tests your project wrote stay.

   One rule of the updater to narrow: if `dydo.json` records a `dydoVersion`, use only the upgrade steps
   and merge normalisations of the releases after it, however old a page's base is. Older ones would
   change the project's own wording.
3. **During the merge, follow these moves, splits and rewrites.** Carry the project's edits to the new
   place. Before you remove an old path, search every tracked file for it, code, tests and CI included.
   A project's own test may read the page. Show the user each hit outside the docs and ask before
   changing it. In historical records keep the words and point only the link at the new page. A rule you
   carry over may name things 4.0.0 retired, such as Merge tickets or `Ready to Merge`. Reword it in the
   new terms, show the user the old and the new wording, and ask about each one that contradicts the new
   text.
   - `skills/roles/crew/research/` is now `skills/engineering/research/`. Move an edited copy too:
     two skills with one name stop `setup-skills.mjs`.
   - `dydo/guides/working-tree-contract.md` is now `dydo/guides/working-tree-standard.md`. The text is
     new and much shorter, so show the user each project rule from the old page and ask whether it goes
     into the new one.
   - `dydo/reference/dydo-commands.md` is now a short list. Its text moved to the pages beside it whose
     names start with `dydo-commands-`. Look up each edit the project made in the old page, removals
     included, and make it in the page the text moved to.
   - `ticket-captain`, `wayfinder`, `chief-of-staff`, `retro`, `overnight-mode`,
     `linear-workspace-standard.md` and `dydo-glossary.md` are largely rewritten. Where the project
     edited one, take the new text, show the user their edits, and ask where each one goes.
   - A `dydo/guides/testing-strategy.md` the project wrote itself stays, even if an earlier update
     recorded it as kept. Change only its mentions of removed skills, as in step 4.
   - `THIRD-PARTY-NOTICES.md` is now the folder `third-party-notices/`. If the project had cut parts of
     the old file, ask whether those pages stay out. If they do, take their rows out of the folder's
     `README.md` too.
   - If `AGENTS.md` is the project's own text, put dydo's entry point above it, under the project's name
     as the heading. Then show the user each of their lines that contradicts the new ones, such as one
     that names the admiral, and ask about it.
4. **During the merge, retire these skills.** Remove a copy the project never edited. For an edited one,
   show the user the edits and ask whether they go into the replacement, stay as a skill of the
   project's own, or go. Change each live mention of a removed skill to the replacement. Mentions of a
   skill the user kept stay.

   | Retired | Use instead |
   | --- | --- |
   | `admiral` | `coordinator` |
   | `code-writer`, `docs-writer` | `implement`, loaded by a `ticket-captain` |
   | `reviewer`, `inquisitor` | `review`, loaded by a `ticket-captain` |
   | `scout` | the agent's own helpers |
   | `what-would-balazs-do` | `council` |

   New skills: `animatic`, `author-principles`, `coordinator`, `council`, `gg`, `grill-with-docs`,
   `implement`, `papercut`, `review`, `setup-animatic`, `tdd`, `tech-principles`, `to-spec` and the moved
   `research`. A project skill already at one of these paths stays untouched until the user decides.
5. **During the merge, decide about `dydo/guides/coding-standards.md`.** dydo no longer ships it. Its
   general advice is now in the `tech-principles` skill, and rules a tool can check are listed in
   `dydo/reference/stacks/`. Remove a copy the project never edited. For an edited one, show the user the
   project's own rules and ask. They can keep the page as their own, or turn the rules into lint settings
   and a principles skill with `/author-principles`.
6. **After the merge, fix what `dydo check` newly reports.** Show the user the list before editing their
   pages.
   - A link whose upper or lower case differs from the file's name is now broken on Linux.
   - Older versions skipped a link that follows inline code broken over two lines. "Link missing .md
     extension" on a file that exists means the page links to something other than a document or an
     image. Name such a file in inline code instead.
   - Any tracked file under `dydo/project/changelog/` that isn't a Markdown page now fails the check:
     logs and archives, and pictures too. So does a page with the executable bit. Each stops
     `gh pr create`, as in step 1. Ask before removing or moving a file.
7. **After the merge, let large files through.** Four files dydo ships are over the token limit. With
   the user's OK, list those the project gained or changed in `token-limit.ignore` at the project root,
   each under its own `#` line with the reason:
   - `skills/engineering/statechart/scripts/pnpm-lock.yaml`
   - `skills/engineering/verify-dydo/resources/officer-transition/guard-mode-set-corpus.json`
   - `skills/engineering/verify-dydo/scripts/officer_transition.py`
   - `skills/productivity/animatic/kit/house.css`

   `dydo token-limit --base <branch>` shows what is left. It also names the project's own files over
   the limit, if the update changed as little as one link in them or carried the project's rules into
   them. `dydo pr-ready` refuses the update's pull
   request while one is left. Show the user that list and suggest the shortest way through: add each file
   to `token-limit.ignore`, with the reason "over the limit before 4.0.0" or "holds the project's own
   rules", and shorten it another day. They can also shorten or split a file now, or set another limit with
   `tokenLimit.tokens` in `dydo.json`. If they leave a file as it is, the updater's token-limit proof
   counts as met once the file is in the report with their answer, but `dydo pr-ready` goes on refusing.
8. **After the merge, take out exceptions for dydo's old tests.** If the project's own test or lint
   settings make an exception for `skills/engineering/statechart/scripts/test`, ask the user and remove it.
9. **After the merge, move your feature specs.** dydo no longer ships `dydo/reference/working-specs/`. If
   the project has specs of its own there, show the user the list and ask, for each, whether to move it
   to a Linear document on its Project, keep it, or delete it. Change nothing without that answer.
10. **After the merge, name your models.** Ask the user which models and effort levels their agents may
    use, and write them in `skills/roles/officers/ticket-captain/resources/roster.md`, in place of
    `{roster_placeholder}`. Captains choose from that page.
    <!-- GAP(roster): dydo still ships the placeholder; Balázs's list is open. -->
11. **After the merge, look at `testing.runner` in `dydo.json`.** dydo now looks for a bare name on `PATH`
    only. If the first item is the plain name of a file in the project, such as `run.sh`, it has to become
    a path, `./run.sh`. Names of installed programs, such as `python`, stay, if they are on the `PATH`
    of every machine that runs the checks. The guard protects
    `dydo.json`, so give the user the line to change. Without a `testing.runner`, skip this step.
12. **After the merge, move scripts from `dydo clean` to `dydo archive clean`,** with the user's OK. The
    arguments stay the same, and `dydo clean --archive` becomes `dydo archive list`. The old name still
    works, so this can wait. A script that writes `dydo` twice, as in `dydo dydo check`, can't: that now
    runs nothing and exits 2. Two answers of `clean` changed:
    - For a worktree in T3's folder both now exit 0 and remove nothing, where `dydo clean` exited 2.
    - Both now exit 2 and keep a worktree that is in the middle of a merge, rebase or bisect, or
      has unresolved conflicts.

    Show T3 Code users [T3 worktrees](./dydo-4-0-0-what-changed.md#commands).
13. **After the merge, update a check of your pull request texts.** If the project checks them against the
    `pr` skill, show the user and update the check and its examples. The door line now comes first,
    `## Merge Danger` became `## Blast Radius`, and `## Independent review` holds one line. A check that
    reads its rules from the skill's template may otherwise stop looking at the door and the review.
14. **After activation, tell the user to update every machine before others pull the new hooks.**
    `.claude/settings.json`, `.codex/hooks.json` and `.codex/rules/dydo.rules` change. They go into the
    update's commit, which is the user's.
    - Everyone who works on the project installs 4.0.0, as in step 1, before that commit reaches a branch
      they pull. **A dydo of 3.4.1 or older can't run the new Claude hook. A fresh clone there has no
      guard. Claude Code shows only a "hook failed" notice.** One from 3.5.0 to 3.6.0 still guards, but
      shows an error after each file an agent writes.
    - Everyone who uses Codex, the user included, reopens the project after the change and trusts the
      changed hooks. **Until they do, their Codex runs without the guard.**
    - `dydo init <host> --join` now stops at a `.claude/settings.local.json` or `.codex/hooks.json` with a
      slip in its JSON, such as a comma too many or a `//` comment. Show the user the message. Once the
      slip is corrected, run it again.
    - `dydo init codex` also stops, naming an "ambiguous table header", when `.codex/config.toml` has tables
      such as `[agents.reviewer]` but no `[agents]` line. Add an empty `[agents]` line above them.
    - A checkout last set up by 3.4.1 or older stays guarded. It shows an error when an agent stops, until
      `dydo init <host> --join` runs there.
15. **After activation, refresh two warnings in `dydo.json`.** `dydo adopt` doesn't change a warning that
    is already there, so a project from 3.6.0 keeps the old install warning, which misses
    `dotnet package add` and stops some harmless restores. For it and the warning about documents outside
    `dydo/`, compare `pattern` with the `dydo.json` of the updater's reference install. The old defaults
    are `InstallNudge` and `DocsOutsideDydoNudge` in `Services/ConfigFactory.cs` at the `v3.6.0` tag.
    Where the project still has the old default, show the user the new `pattern`. The user pastes it in,
    or opens the file for the agent with `dydo guard lift 30 dydo.json`. Leave a pattern the project
    changed. The new install warning also speaks up for a restore with extra options, such as
    `npm ci --no-audit`.
16. **After activation, look at the shell profile.** Older versions could add dydo's completion lines many
    times, which slows every new shell. If the user's profile holds more than one
    `# dydo shell completions` block, show them the count and ask before removing the extra ones.
    If `~/.bash_profile` holds nothing but dydo's lines and the user has a `~/.profile` or
    `~/.bash_login`, an older dydo made it, and bash skips the user's own file at login. Ask before
    deleting it.
17. **After activation, check where your secrets are.** If `dydo/files-off-limits.md` lists a file to hide its
    content from agents, tell the user that a search of its folder can still print it. Moving it out of
    the folders agents work in is the user's decision.
18. **After activation, prepare `dydo merge`,** if the user's agents use it. Ask the user to set
    `LINEAR_API_KEY` where the agents run. Without it every merge is refused. Check that `git --version` is
    2.40 or later there. Pull requests already open need a PASS line that ends with
    `; review <Review ticket>`.
19. **After activation, ask whether agents may merge into the default branch.** Without a `guardPaths` list
    in `dydo.json` on that branch, nothing lands there without the user's click, as before. To turn it on,
    the user adds the list: the paths whose change must wait for them, such as CI workflows, the files that
    wire the guard, the scripts their checks run, and database migrations. Every entry must match a file on
    that branch, or `dydo merge` lands nothing there. `dydo/reference/dydo-merge-into-master.md` has the
    rules.
20. **After activation, add the new labels in Linear, with the user's OK.** Add `Review` and `Wayfinding`
    to the `Type` group. Add a `Scope` group with `Leaf evidence check`, `Ticket review`,
    `Feature / Milestone` and `Inquisition`. Put `Merge` and the old `Inquisition` Type on no new ticket.
    Old tickets keep them. After the first manual rename below, create whichever of the Linear projects
    `Papercuts` and `CI findings` the team still lacks, also with the user's OK. Create no `Papercuts`
    while an `Agent friction` project still waits for its rename.
21. **After the update has landed on the default branch, retire three statuses in Linear.** Until then,
    list this step for the user as pending. Ask the workspace owner to delete the ticket statuses
    `Implementing`, `In Review` and `Ready to Merge`, after moving any open ticket in them to
    `In Progress`. Delete only those three. A status the team added itself is the owner's to keep. dydo's
    own seven are `FutureFeature`, `Backlog`, `Todo`, `In Progress`, `Done`, `Canceled` and `Duplicate`, in
    that order. Keep Sub-issue auto-close off.
    <!-- GAP(statuses): holds once dydo's skills stop setting In Review; Balázs's answer is open. -->

### Manual renames

1. **Papercuts project.** A team with no `Agent friction` Linear project skips this step. Otherwise, ask
   the user's OK for the two Linear changes below, on the team of this repository, before making either.
   Make only the changes the user approves, and list each other one for the user as pending, unmade.
   - Rename the `Agent friction` project to `Papercuts`. The `papercut` skill finds the project by that
     name. Until the rename, agents put their papercuts in their final report instead.
   - In its description, replace the filing rule with: "Load the `papercut` skill
     (`skills/productivity/papercut/SKILL.md`) and follow it. The skill owns the filing rule; this
     description does not repeat it."
2. **`gap_check.py` becomes `code_check.py`.** Only for a project that keeps its own copy of dydo's check
   runner. Nothing has to change now: `dydo code-check` and `dydo gap-check` both run whatever file
   `testing.runner` in `dydo.json` names, and the old runner's own commands still work. Tell the user, and
   list the rename as pending unless they want it. If they do, follow "Upgrade steps" in
   [the runner's own page](../2026-12-24/dyd-1373-code-check-runner.md), as one change with one OK. Never
   copy dydo's `gap_check.py` over the project's: it only forwards to other files now, and the project's
   runner would be lost. Two things to know:
   - A runner over the token limit counts as changed when you rename it, so it must be split as well.
   - `gate coverage` is now `report coverage`. Change it in scripts and CI only once the runner itself
     knows the new name. An older one answers `invalid operation syntax`. With the new runner, coverage
     below a percentage no longer fails the run. If yours also held the limits on complexity and
     parameters, run `gate static` for those.

### Merge normalisations

None. The renamed skills and pages have new text, so no word-for-word replacement fits them.

## Files Changed

[What changed](./dydo-4-0-0-what-changed.md#files-changed) lists them by area.

## Related

- [What changed in 4.0.0](./dydo-4-0-0-what-changed.md)
- [dydo 3.6.0](../2026-10-29/dydo-3-6-0-severities-walkthroughs-inquisition-proof.md)
- [Changelog](../../_changelog.md) - Releases and the Upgrade steps rule
