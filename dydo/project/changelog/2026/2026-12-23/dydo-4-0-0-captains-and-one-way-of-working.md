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

Before edits, record `git status --short -uall`. If there's unrelated work, leave the files and
index untouched and start in a fresh worktree at the intended base, even on a retry.

1. **Install the new dydo.** Until you have it, don't run `dydo clean`: it can lose commits, as the end of
   this step explains.
   - Before updating, switch scripts and CI jobs that install dydo from npm (last version 3.5.1)
     to the NuGet tool or a matching GitHub release archive. Check
     [what the machine needs](../../../../guides/getting-started.md#1-install-or-update-dydo).
   - On each machine, follow [Update the CLI](https://github.com/BalazsOrg/dydo/blob/v4.0.0/skills/productivity/update-dydo/resources/cli.md)
     outside the project to avoid its `global.json`. Install 4.0.0 beside the old copy in an empty
     folder. Replace the working copy only if that folder's `dydo version` prints `dydo version 4.0.0`.
     Otherwise stop. Retry an interrupted update at once.
   - In a new shell, check that only the new copy is on `PATH` and `dydo version` still prints 4.0.0.

   The new dydo is stricter at once, in every project on the machine. So before agents work again, run
   these two in each project:
   - `dydo validate`. The new guard refuses every call an agent makes, even reading a file, while
     `dydo.json` isn't valid JSON or UTF-8, or holds `null` where dydo expects a value. Agents can't
     repair the file, so correct the errors it names yourself.
   - `git ls-files dydo/project/changelog`. The guard refuses `gh pr create` for files outside the
     [changelog rules](../../_changelog.md). Save older pages as UTF-8 and stage them with `git add`.
     Commit and push the fixes in step 6 before opening a PR.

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

   The updater leaves out dydo's skill tests, removes and lists unchanged copies, and keeps
   edited and project tests. It updates `statechart` through the CLI to keep its receipt valid.

   If `dydo.json` records a `dydoVersion`, use only later releases' upgrade steps and merge
   normalisations, even for an older base. Earlier ones could rewrite the project's wording.
3. **During the merge, follow these moves, splits and rewrites.** Carry the project's edits to the new
   place. Before you remove an old path, search every tracked file for it, code, tests and CI included.
   While something outside the docs reads the page, keep it there and list both.

   **Find local rules before retiring or rewriting a page or skill.** Compare with its base,
   resources included. Ignore punctuation alone. Show the user each rule verbatim, any conflicts
   and a proposed destination under `## This project's own rules` in the successor (for `scout`,
   use the prompt in step 4). The user decides where each goes. Keep the source and, at a
   collision, both successor versions until you verify each rule in its chosen home with
   retired names updated, or record the user's decision to drop it.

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
     edited one, preserve its local rules as above before taking the new text.
   - A `dydo/guides/testing-strategy.md` the project wrote itself stays, even if an earlier update
     recorded it as kept. Change only its mentions of removed skills, as in step 4.
   - `THIRD-PARTY-NOTICES.md` is now the folder `third-party-notices/`. Take it whole,
     even if the project had cut parts of the old file: the licences go with the skills.
     An old file with the project's own notices stays beside it.
   - Where Git ignores a new file of dydo's, as with `*.png`, use `git add -f -- <file>`, or it is silently missing.
   - If `AGENTS.md` is the project's own text, put dydo's entry point above it, under the project's name
     as the heading. List each of their lines that contradicts the new ones, such as one that names the
     admiral, beside the diff you show them.
4. **During the merge, retire these skills.** Only after step 3, remove them and update live mentions.

   | Retired | Use instead |
   | --- | --- |
   | `admiral` | `coordinator` |
   | `code-writer`, `docs-writer` | `implement`, loaded by a `ticket-captain` |
   | `reviewer`, `inquisitor` | `review`, loaded by a `ticket-captain` |
   | `scout` | the helper prompt under **Native helpers** in `skills/engineering/research/SKILL.md` |
   | `what-would-balazs-do` | `council` |

   New skills: `animatic`, `author-principles`, `coordinator`, `council`, `grill-with-docs`,
   `implement`, `papercut`, `review`, `setup-animatic`, `tdd`, `tech-principles`, `to-spec` and the moved
   `research`. Keep a project skill already there. Show missing dependencies with that choice.
   The coordinator's `survivors.md` needs `review/resources/break.md` and its `envoy-brief.md`
   needs `council/resources/prepare.md`.
5. **During the merge, decide about `dydo/guides/coding-standards.md`.** dydo no longer ships it. Its
   general advice is now in the `tech-principles` skill, and rules a tool can check are listed in
   `dydo/reference/stacks/`. Remove a copy the project never edited. An edited one stays as the project's own page. The
   user can turn its rules into lint settings and a principles skill with `/author-principles` later.
6. **After the merge, fix what `dydo check` newly reports,** and list the pages you changed.
   - A link whose upper or lower case differs from the file's name is now broken on Linux.
   - Older versions skipped links after inline code spanning two lines. Keep links to existing
     evidence such as `run.log` or a file without an extension. Fix broken targets.
   - The check reads Git's index. Keep only non-executable UTF-8 Markdown in the changelog.
     Stage conversions with `git add`. Ask before moving or removing logs, archives or pictures.
   - The folder that `structure.root` in `dydo.json` names has to exist and hold an `index.md`. `check` read
     another `docs/` folder before, or none, and said that all was well. `dydo index` writes a missing index.
   - A folder name is read whole, so `1. Getting Started` or `api.V2_Draft` is an error now.
   - The `date` of a decision or changelog page has to be a real day, written `YYYY-MM-DD`.
7. **After the merge, check large files.** `dydo token-limit --base <branch>` skips unchanged
   skills shipped by dydo. Even a link edit can put a project file in scope. Undo needless
   edits and minimise the rest. Show the user each remaining file, size and proposed fix with
   the protected files. Propose splitting hand-written files, including tests and tailored skills.
   An exception needs a separate ticket, council review and then the project owner's approval.
   This PR cannot grant it. Only files nobody writes by hand can get a new ignore entry in
   this PR, with the user's OK, a reason and review. Report declined or pending decisions.
   `dydo pr-ready` still refuses the PR while any file fails the limit.
8. **After the merge, take out exceptions for dydo's old tests.** If the project's own test or lint
   settings make an exception for `skills/engineering/statechart/scripts/test`, remove it and list it.
9. **After the merge, leave your feature specs where they are.** dydo no longer ships
   `dydo/reference/working-specs/`. If the project has specs of its own there, keep the folder with its
   index page and list the specs. The user can move each to a Linear document on its Project later.
10. **After the merge, name your models.** Captains choose from
    `skills/roles/officers/ticket-captain/resources/roster.md`. The short list it ships with is a
    placeholder that works. Keep a list the project already wrote. Tell the user that they can write their
    own there any time.
11. **After the merge, check `testing.runner`**, if set in `dydo.json`. For a bare name such as
    `python`, dydo searches only absolute directories on `PATH`. Activate the venv on each machine
    or name a path such as `./.venv/bin/python`. For a project file use `./run.sh` in place of
    `run.sh`. Give the user the change to this protected file.
12. **After the merge, list scripts that call `dydo clean`.** The old name still works, so they stay. The
    new one is `dydo archive clean`, with the same arguments, and `dydo clean --archive` is now
    `dydo archive list`. A script that writes `dydo` twice, as in `dydo dydo check`, needs the
    second one gone: that now runs nothing and exits 2. Two answers changed
    for a worktree that the script names:
    - For a worktree in T3's folder both now exit 0 and remove nothing, where `dydo clean` exited 2.
    - Both now exit 2 and keep a worktree that is in the middle of a merge, rebase or bisect, or
      has unresolved conflicts. With `--all` it is only skipped, and doesn't make the run exit 2.

    `dydo archive` disables Git terminal prompts and uses OpenSSH batch mode. An askpass program
    or credential helper can still prompt. Load passphrase-protected keys into an SSH agent first.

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

1. **Papercuts project.** Use the recorded project ID, even after a rename. If none is
   recorded, find this team's `Agent friction` project and skip if absent. Never select by
   the name `Papercuts`. Ask once about both edits and record the ID and the user's
   decisions before editing. On retry check both edits independently. Apply only approved
   changes and list the rest as pending.
   - Rename it to `Papercuts` so the `papercut` skill can find it.
   - In its description, replace the filing rule with: "Load the `papercut` skill
     (`skills/productivity/papercut/SKILL.md`) and follow it. The skill owns the filing rule; this
     description does not repeat it."
2. **`gap_check.py` becomes `code_check.py`.** Skip projects that never had this runner. The rename
   is optional. List it as pending without approval. With one OK, use
   [the runner's upgrade steps](../2026-12-24/dyd-1373-code-check-runner.md). On retry override
   that page's skip rule. Check both script names, `gap_check.json`, `code_check.json`,
   `testing.runner` and all live callers. Finish only missing moves and edits, then repeat
   the original check against the recorded result. Never overwrite the project's runner or a
   conflicting destination. Both dydo commands still use the configured runner.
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
