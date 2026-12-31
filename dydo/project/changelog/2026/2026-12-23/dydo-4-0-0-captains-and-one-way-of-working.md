---
area: general
type: changelog
date: 2026-12-23
---

# dydo 4.0.0 - One captain per ticket, new skills and a checked updater

## Summary

On macOS and most Linux machines `dotnet tool` now installs a native dydo with .NET built in. On a busy Linux machine its guard answered
`git status` in 15 ms, where 3.6.0 took 662 ms.

In 4.0.0 every agent that holds a ticket is that ticket's captain. The separate crew skills, such as
`code-writer` and `reviewer`, are gone, and their work is described in skills any captain can use. One
command, `dydo archive`, removes branches and worktrees and saves your work first, with
[a few exceptions](./dydo-4-0-0-work-no-longer-lost.md#what-400-can-still-lose).

Most of the upgrade runs by itself. It keeps what you wrote and lists every choice it made for you.
These parts are yours: update dydo on every machine, trust the changed Codex hooks, apply the changes to
`AGENTS.md`, `dydo.json` and other protected files, decide about your own files over the size limit, and
change the ticket statuses in Linear.

[What changed](./dydo-4-0-0-what-changed.md) tells you what is different afterwards. Read
[what the guard still misses](./dydo-4-0-0-what-changed.md#what-the-guard-still-misses) before you rely
on it.

## Upgrade steps

1. **Install the new dydo.** Until you have it, don't run `dydo clean`: it can lose commits, as the end of
   this step explains.
   - Run `dotnet tool update -g dydo`, outside your project, because a `global.json` there can stop it. It
     needs a .NET SDK, 10 or later. When it is cut off, run it again at once: until then there may be no
     `dydo`, and without one there is no guard.
   - Open a new shell. `which -a dydo` lists the new copy alone, and `dydo version` prints `dydo version 4.0.0`.
   - The native program is for macOS and for Linux with glibc 2.27 or later, on x64 and arm64. Every other machine, Windows
     and Alpine Linux included, runs dydo on the installed .NET.
     [The install page](../../../../guides/getting-started.md#1-install-or-update-dydo) says what it needs there.

   The new dydo is stricter at once, in every project on the machine. So before agents work again, run
   these two in each project:
   - `dydo validate`. The new guard refuses every call an agent makes, even reading a file, while
     `dydo.json` isn't valid JSON or UTF-8, or holds `null` where dydo expects a value. Agents can't
     repair the file, so correct the errors it names yourself.
   - `git ls-files dydo/project/changelog`. While it lists a file that isn't a Markdown page, such as a
     picture or a log, the guard refuses every `gh pr create`, saying "This PR would not match the
     branch in your tree". Move such files elsewhere and commit that, now or in step 6.

   **Why no `dydo clean` before 4.0.0:** in 3.6 it can delete a branch whose commits exist nowhere
   else, such as a reverted experiment or the single commits of a squash-merged branch. Tell your agents
   too, because the old rules have them run it after a merge. Until Git cleans up,
   `git fsck --lost-found` may still find lost commits.
2. **Before the update, start from the 4.0.0 updater.** Open
   `skills/productivity/update-dydo/SKILL.md` from the `v4.0.0` tag, in a clone of dydo's repository
   outside your project. Follow that copy from its step 1, in your own top-level session. Leave your
   project's copy in place for the merge. If an older updater brought you here, stop before it merges
   and start with the 4.0.0 copy.

   **If the update stops during the merge,** put only its own edits back to how they were before the merge. If you can't tell
   them apart, stop and ask. Then start again at the updater's step 4. **If the project ever adopted a preview,** compare its
   files with every commit of the clone, not only the tags: one that equals dydo's file at the matching path is dydo's.

   The new updater doesn't copy the tests dydo keeps for its own skills. It removes the unchanged copies
   an older update brought in, and lists them. A copy your project changed stays until you decide, and
   tests your project wrote stay.

   One rule of the updater to narrow: if `dydo.json` records a `dydoVersion`, use only the upgrade steps
   and merge normalisations of the releases after it, however old a page's base is. Older ones would
   change the project's own wording.
3. **During the merge, follow these moves, splits and rewrites.** Carry the project's edits to the new
   place. Before you remove an old path, search every tracked file for it, code, tests and CI included.
   While something outside the docs reads the page, keep it there and list both.

   **A rule the project added to a page or skill that is gone or rewritten** goes to the end of its
   successor, under `## This project's own rules`, in the project's words, with retired names replaced.
   Leave out one that contradicts the new text or speaks only of retired things, such as Merge tickets,
   and list it with its words. The user decides about those later. Don't carry over differences in punctuation alone.

   **Links to a page that is gone,** in old records too, get a new target and keep their words:

   | Old target | New target |
   | --- | --- |
   | `guides/working-tree-contract.md` | `guides/working-tree-standard.md`, with the `#heading` only if the new page has it |
   | `guides/coding-standards.md`, once removed | `reference/stacks/_stacks.md` |
   | `reference/working-specs/_working-specs.md`, once removed | `reference/feature-spec-convention.md` |

   - `skills/roles/crew/research/` is now `skills/engineering/research/`. Move an edited copy too:
     two skills with one name stop `setup-skills.mjs`.
   - `dydo/guides/working-tree-contract.md` is now `dydo/guides/working-tree-standard.md`.
   - `dydo/reference/dydo-commands.md` is now a short list. Its text moved to the pages beside it whose
     names start with `dydo-commands-`. Look up each edit the project made in the old page, removals
     included, and make it in the page the text moved to.
   - `ticket-captain`, `wayfinder`, `chief-of-staff`, `retro`, `overnight-mode`,
     `linear-workspace-standard.md` and `dydo-glossary.md` are largely rewritten. Where the project
     edited one, take the new text.
   - A `dydo/guides/testing-strategy.md` the project wrote itself stays, even if an earlier update
     recorded it as kept. Change only its mentions of removed skills, as in step 4.
   - `THIRD-PARTY-NOTICES.md` is now the folder `third-party-notices/`. Take it whole,
     even if the project had cut parts of the old file: the licences go with the skills.
     An old file with the project's own notices stays beside it.
   - Where Git ignores a new file of dydo's, as with `*.png`, use `git add -f -- <file>`, or it is silently missing.
   - If `AGENTS.md` is the project's own text, put dydo's entry point above it, under the project's name
     as the heading. List each of their lines that contradicts the new ones, such as one that names the
     admiral, beside the diff you show them.
4. **During the merge, retire these skills.** Remove them. What the project had added to one goes into its
   replacement, as step 3 says for rules. Change each live mention of a removed skill to the replacement.

   | Retired | Use instead |
   | --- | --- |
   | `admiral` | `coordinator` |
   | `code-writer`, `docs-writer` | `implement`, loaded by a `ticket-captain` |
   | `reviewer`, `inquisitor` | `review`, loaded by a `ticket-captain` |
   | `scout` | the agent's own helpers |
   | `what-would-balazs-do` | `council` |

   New skills: `animatic`, `author-principles`, `coordinator`, `council`, `gg`, `grill-with-docs`,
   `implement`, `papercut`, `review`, `setup-animatic`, `tdd`, `tech-principles`, `to-spec` and the moved
   `research`. A project skill already at one of these paths stays as it is.
5. **During the merge, decide about `dydo/guides/coding-standards.md`.** dydo no longer ships it. Its
   general advice is now in the `tech-principles` skill, and rules a tool can check are listed in
   `dydo/reference/stacks/`. Remove a copy the project never edited. An edited one stays as the project's own page. The
   user can turn its rules into lint settings and a principles skill with `/author-principles` later.
6. **After the merge, fix what `dydo check` newly reports,** and list the pages you changed.
   - A link whose upper or lower case differs from the file's name is now broken on Linux.
   - Older versions skipped a link that follows inline code broken over two lines. "Link missing .md
     extension" on a file that exists means the page links to something other than a document or an
     image. Name such a file in inline code instead.
   - Any tracked file under `dydo/project/changelog/` that isn't a Markdown page now fails the check:
     logs and archives, and pictures too. So does a page with the executable bit. Each stops
     `gh pr create`, as in step 1. Ask before removing or moving a file.
   - The folder that `structure.root` in `dydo.json` names has to exist and hold an `index.md`. `check` read
     another `docs/` folder before, or none, and said that all was well. `dydo index` writes a missing index.
   - A folder name is read whole, so `1. Getting Started` or `api.V2_Draft` is an error now.
   - The `date` of a decision or changelog page has to be a real day, written `YYYY-MM-DD`.
7. **After the merge, ask about the project's own large files.** dydo passes over the skill files it
   ships, as long as the project hasn't edited them. `dydo token-limit --base <branch>` names the
   project's own files over the limit, if the update changed as little as one link in them, and dydo's
   files that carry the project's rules. `dydo pr-ready` refuses the update's pull
   request while one is left. Exempt none of them yourself. Take back a change the update doesn't need, and
   keep the others small. Put each file still named, with its size and your proposed answer, before the
   user together with the protected files: split it later, with a ticket, or exempt it. On their yes, add it
   with that ticket or reason to the ignore file the command names.
8. **After the merge, take out exceptions for dydo's old tests.** If the project's own test or lint
   settings make an exception for `skills/engineering/statechart/scripts/test`, remove it and list it.
9. **After the merge, leave your feature specs where they are.** dydo no longer ships
   `dydo/reference/working-specs/`. If the project has specs of its own there, keep the folder with its
   index page and list the specs. The user can move each to a Linear document on its Project later.
10. **After the merge, name your models.** Captains choose from
    `skills/roles/officers/ticket-captain/resources/roster.md`. The short list it ships with is a
    placeholder that works. Keep a list the project already wrote. Tell the user that they can write their
    own there any time.
11. **After the merge, look at `testing.runner` in `dydo.json`.** dydo now looks for a bare name on `PATH`
    only. If the first item is the plain name of a file in the project, such as `run.sh`, it has to become
    a path, `./run.sh`. Names of installed programs, such as `python`, stay, if they are on the `PATH`
    of every machine that runs the checks. The guard protects
    `dydo.json`, so give the user the line to change. Without a `testing.runner`, skip this step.
12. **After the merge, list scripts that call `dydo clean`.** The old name still works, so they stay. The
    new one is `dydo archive clean`, with the same arguments, and `dydo clean --archive` is now
    `dydo archive list`. A script that writes `dydo` twice, as in `dydo dydo check`, needs the
    second one gone: that now runs nothing and exits 2. Two answers changed
    for a worktree that the script names:
    - For a worktree in T3's folder both now exit 0 and remove nothing, where `dydo clean` exited 2.
    - Both now exit 2 and keep a worktree that is in the middle of a merge, rebase or bisect, or
      has unresolved conflicts. With `--all` it is only skipped, and doesn't make the run exit 2.

    Over SSH, `dydo archive` now asks nothing: no passphrase, no password, no question about an unknown host.
    Tell the user to load a key that has a passphrase into an ssh agent first.

    Show T3 Code users [T3 worktrees](./dydo-4-0-0-what-changed.md#commands).
13. **After the merge, update a check of your pull request texts.** If the project checks them against the
    `pr` skill, update the check and its examples, and list that. The door line now comes first,
    `## Merge Danger` became `## Blast Radius`, and `## Independent review` holds one line. A check that
    reads its rules from the skill's template may otherwise stop looking at the door and the review.
14. **After activation, tell the user to update every machine before others pull the new hooks.**
    `.claude/settings.json`, `.codex/hooks.json` and `.codex/rules/dydo.rules` change. They go into the
    update's commit, which is the user's.
    - Everyone who works on the project installs 4.0.0, as in step 1, before that commit reaches a branch
      they pull. A 3.6.0 still guards with the new hooks, but shows an error after each file an agent writes.
    - Everyone who uses Codex, the user included, reopens the project after the change and trusts the
      changed hooks. **Until they do, their Codex runs without the guard.**
    - **If `dydo init <host> --join` ends with an error, the guard may be off.** Show the user the message,
      cure the cause it names, and run it again until it succeeds. It now also stops at a
      `.claude/settings.local.json` or `.codex/hooks.json` with a slip in its JSON, such as a comma too
      many or a `//` comment.
    - `dydo init codex` also stops, naming an "ambiguous table header", when `.codex/config.toml` has tables
      such as `[agents.reviewer]` but no `[agents]` line. Add an empty `[agents]` line above them.
15. **After activation, refresh two warnings in `dydo.json`.** `dydo adopt` doesn't change a warning that
    is already there, so a project from 3.6.0 keeps the old install warning, which misses
    `dotnet package add` and stops some harmless restores. For it and the warning about documents outside
    `dydo/`, compare `pattern` with the `dydo.json` of the updater's reference install. The old defaults
    are `InstallNudge` and `DocsOutsideDydoNudge` in `Services/ConfigFactory.cs` at the `v3.6.0` tag.
    Where the project still has the old default, show the user the new `pattern`. The user pastes it in,
    or opens the file for the agent with `dydo guard lift 30 dydo.json`. Leave a pattern the project
    changed. The new install warning also speaks up for a restore with an option it doesn't know, such as
    `dotnet restore --no-cache`.
16. **After activation, look at the shell profile.** Older versions could add dydo's completion lines many
    times, which slows every new shell. If the user's profile holds more than one
    `# dydo shell completions` block, tell them the count. The file is theirs: remove the extra ones only
    on their word.
    If `~/.bash_profile` holds nothing but dydo's lines and the user has a `~/.profile` or
    `~/.bash_login`, an older dydo made it, and bash skips the user's own file at login. Ask before
    deleting it.
17. **After activation, check where your secrets are.** If `dydo/files-off-limits.md` lists a file to hide its
    content from agents, tell the user that a search of its folder can still print it. Moving it out of
    the folders agents work in is the user's decision.
18. **After activation, prepare `dydo merge`,** if the user's agents use it. Ask the user to set
    `LINEAR_API_KEY` where the agents run. Without it every merge is refused. Check that `git --version` is
    2.40 or later there. Pull requests already open need a PASS line that ends with
    `; review <Review ticket>`: its key or its plain address. A link with a title of its own is refused.
19. **After activation, leave merges into the default branch to the user.** Without a `guardPaths` list
    in `dydo.json` on that branch, nothing lands there without their click, as before. To let agents do it,
    the user adds the list: the paths whose change must wait for them, such as CI workflows, the files that
    wire the guard, the scripts their checks run, and database migrations. Every entry must match a file on
    that branch, or `dydo merge` lands nothing there. `dydo/reference/dydo-merge-into-master.md` has the
    rules.
20. **After activation, add the new labels in Linear.** Add `Review` and `Wayfinding`
    to the `Type` group. Add a `Scope` group with `Leaf evidence check`, `Ticket review`,
    `Feature / Milestone` and `Inquisition`. Put `Merge` and the old `Inquisition` Type on no new ticket.
    Old tickets keep them. After the first manual rename below, create whichever of the Linear projects
    `Papercuts` and `CI findings` the team still lacks, and list them. Create no `Papercuts`
    while an `Agent friction` project still waits for its rename.
21. **After the update has landed on the default branch, retire three statuses in Linear.** Until then,
    list this step for the user as pending. Ask the workspace owner to delete the ticket statuses
    `Implementing`, `In Review` and `Ready to Merge`, after moving any open ticket in them to
    `In Progress`. Delete only those three. A status the team added itself is the owner's to keep. dydo's
    own seven are `FutureFeature`, `Backlog`, `Todo`, `In Progress`, `Done`, `Canceled` and `Duplicate`, in
    that order. Keep Sub-issue auto-close off.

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
   - A renamed runner over the token limit must be split too, unless the project's ignore file lists it.
   - `gate coverage` is now `report coverage`. Change it in scripts and CI only once the runner itself
     knows the new name. An older one answers `invalid operation syntax`. With the new runner, coverage
     below a percentage no longer fails the run. If yours also held the limits on complexity and
     parameters, run `gate static` for those.

### Merge normalisations

None. The renamed skills and pages have new text.

## Files Changed

[What changed](./dydo-4-0-0-what-changed.md#files-changed) lists them by area.

## Related

- [What changed in 4.0.0](./dydo-4-0-0-what-changed.md)
- [Work that earlier versions could lose](./dydo-4-0-0-work-no-longer-lost.md)
- [dydo 3.6.0](../2026-10-29/dydo-3-6-0-severities-walkthroughs-inquisition-proof.md)
- [Changelog](../../_changelog.md)
