---
area: general
type: changelog
date: 2026-12-23
---

# dydo 4.0.0 - One captain per ticket, new skills and a checked updater

> **Draft.** Every open point below starts with `GAP(` and names the ticket or pull request that
> settles it. GAP(DYD-1076): the release date, this folder's date and the version.

## Summary

Every agent on a ticket is now that ticket's captain. The separate crew roles, such as code-writer
and reviewer, are gone. Their work is now described in skills any captain can use, such as
`implement` and `review`. The admiral is now the coordinator.

You need to do four things yourself: start from the new updater, delete three Linear statuses,
rename one Linear project, and list the models your agents may use. The updater does the rest, and
asks before it changes anything you wrote.

## What changed for you

- **Skills.** 13 new skills and 7 retired ones; `research` moved. Steps 3 and 4 list them.
- **Reviews.** A review is its own Linear ticket. A problem that must be fixed now becomes a Bug
  under the ticket that was reviewed.
- **AGENTS.md.** It gains the section "How work happens here": one agent holds one ticket, when a
  ticket is the right size, and that every agent on a ticket is its captain. The updater merges it
  into your `AGENTS.md` and keeps what you wrote there.
- **File size.** `dydo pr-ready` refuses a branch that adds or changes a file over 5,000 tokens,
  counted as bytes divided by 4. Files you don't touch are not checked.
- **Pull requests.** `dydo pr-ready --opening` lets a writer open a pull request before its review.
- **Survey.** `dydo survey board <project>` shows a Linear Project's open work: what runs, who holds
  it, and what waits on you. It opens with work that has gone quiet. `dydo survey <project>` no
  longer reports on the old lane ledger.
- **Archive.** `dydo archive` deletes a branch or worktree only after it has saved a copy you can
  restore for 30 days. GAP(DYD-1261): how it replaces `dydo clean`, what happens to the old 90-day
  archive and the `clean` settings in `dydo.json`.
- **Protected files.** `dydo guard lift <minutes> [path]` opens a protected file, such as
  `dydo.json`, for a limited time. Only you can run it, from your own terminal.
- **Link checks.** `dydo check`, `fix` and `graph` follow a link to the exact file. Step 6 covers it.
- **Mode.** `dydo mode set` keeps the old value when a write fails, and `dydo mode show`
  prints `overnight: unknown` and exits 2 when it cannot read its file. It used to say `off`.
- **Tests.** `dydo test` passes its arguments to DYTEST, on Linux. DYTEST is optional and separate,
  and `dydo gap-check` works as before. GAP(DYD-1373): `dydo code-check`. GAP(DYD-971): the default
  gates.
- **Map.** `dydo map` shows open tickets and those closed in the last 3 days, faded. It opens with
  every card collapsed, and the address bar remembers what you expand. A blocker sits left of what
  it blocks, the longest chain is the top row, and the other groups follow, oldest left.
  GAP(DYD-3252): what a card says.
- **Merge.** `dydo merge` now needs `LINEAR_API_KEY`. It reads the Review ticket that the pull
  request's PASS line names, and merges only when that ticket is Done and holds the same PASS. It
  also refuses a conflict before it writes anything, and a branch whose earlier merge was reverted
  until that work is back on it. A required check that a GitHub ruleset ties to an app counts only
  when that app ran it, so a project that fills such a check another way gets its merges refused.
- **Merging into the default branch.** `dydo merge` can land a pull request on `master` or `main`
  without your click when it says it is two-way and its evidence is complete. This stays off until
  you turn it on in step 15. A pull request that changes any `dydo.json` always waits for you.
- **Specs.** A feature's spec is now a Linear document on its Project, not a file in the repository.
  Step 8 covers specs you already have.
- **Decision records.** `dydo check` looks up the principles a record cites in `applies:` and
  `weighed:`. A name it can't find is an error only when it could read your whole list of
  principles. Otherwise it is a warning.
- **Animatics, only if your project made some with a 4.0.0 preview or its own copy of the skill.**
  The first rebuild of each one stops and lists the files in the way, because nothing recorded who
  made them. Nothing is replaced. Run `build` again with `--to <a new folder>`, one folder per
  storyboard and without `-o` or `--sheet`. The movie, `sheet.png` and `build/` go there. Keep
  `--to` on later commands for that storyboard. The `/animatic` skill does this by itself, without
  asking, and tells you where the new video is. Older voice lines may be voiced again, which costs
  money if your voice is a paid one.
- **Usage.** GAP(DYD-1146): `dydo usage`, which shows how much quota each provider has left.

## What happens by itself

- `dydo init <host> --join`, which the updater runs, adds a hook that runs after an agent writes a
  file. It warns about a growing file and about credits in skill text. It never blocks.
- `node setup-skills.mjs` links the new skills and removes the links of retired ones.
- `dydo adopt 4.0.0` records the version. Coming from before 3.6.0, it also adds the warning
  before an agent installs a package.
- `third-party-notices/` replaces `THIRD-PARTY-NOTICES.md`.

## Upgrade steps

1. **Start from the 4.0.0 updater.** Before running `update-dydo`, open
   `skills/productivity/update-dydo/SKILL.md` from the `v4.0.0` tag in a clone outside your
   project. Follow that copy from step 1 in your own top-level session. Leave your project's copy
   in place for the merge. If an older updater brought you to this step, stop before merging and
   start with the 4.0.0 copy.

   The 4.0.0 updater doesn't copy the tests dydo keeps for its own skills. It removes and reports
   the unchanged copies an older update brought in. A copy your project changed stays until you
   decide, and tests your project wrote stay. It also restores the executable bit that older updates
   dropped from the statechart scripts.
2. **After the merge has removed dydo's tests,** take out any exception the project added for
   `skills/engineering/statechart/scripts/test` in its own test or lint settings. Ask first.
3. **During the merge, follow these moves and renames.** Carry the project's edits to the new path.
   - `skills/roles/crew/research/` is now `skills/engineering/research/`. Move an edited copy too:
     two skills with one name stop `setup-skills.mjs`.
   - `dydo/guides/working-tree-contract.md` is now `dydo/guides/working-tree-standard.md`. The text
     is new and much shorter, so show the user each project rule from the old page and ask whether
     it goes into the new one.
4. **During the merge, retire these skills.** Remove a copy the project never edited. For an edited
   one, show the user the edits and ask whether they go into the replacement, stay as a skill of
   the project's own, or go. Then change each live mention to the replacement.

   | Retired | Use instead |
   | --- | --- |
   | `admiral` | `coordinator` |
   | `code-writer`, `docs-writer` | `implement`, loaded by a `ticket-captain` |
   | `reviewer`, `inquisitor` | `review`, loaded by a `ticket-captain` |
   | `scout` | the agent's own helpers |
   | `what-would-balazs-do` | `council` |

   New skills: `animatic`, `author-principles`, `coordinator`, `council`, `gg`, `grill-with-docs`,
   `implement`, `papercut`, `review`, `setup-animatic`, `tdd`, `tech-principles`, `to-spec` and the
   moved `research`. A project skill already at one of these paths stays untouched until the user
   decides.
5. **Decide about `dydo/guides/coding-standards.md`.** dydo no longer ships it. Its general advice
   is now in the `tech-principles` skill, and rules a tool can check are listed in
   `dydo/reference/stacks/`. Remove a copy the project never edited. For an edited one, show the
   user the project's own rules and ask. They can keep the page as their own, or turn the rules
   into lint settings and a principles skill with `/author-principles`.
6. **After the merge, fix what `dydo check` newly reports.** Show the user the list before editing
   their pages.
   - A link whose upper or lower case differs from the file's name is now broken on Linux.
   - Logs, archives and other test output tracked under `dydo/project/changelog/` now fail the
     check. Only Markdown written by people belongs there. Ask before removing a file.
7. **After the merge, let large files through.** Four files dydo ships are over the token limit.
   With the user's OK, list those the project gained or changed in `token-limit.ignore` at the
   project root, each under its own `#` line with the reason:
   - `skills/engineering/statechart/scripts/pnpm-lock.yaml`
   - `skills/engineering/verify-dydo/resources/officer-transition/guard-mode-set-corpus.json`
   - `skills/engineering/verify-dydo/scripts/officer_transition.py`
   - `skills/productivity/animatic/kit/house.css`

   To use another limit for the project, the user sets `tokenLimit.tokens` in `dydo.json`.
8. **After the merge, move your feature specs.** dydo no longer ships
   `dydo/reference/working-specs/`. If the project has specs of its own there, show the user the
   list and ask, for each, whether to move it to a Linear document on its Project, keep it, or
   delete it. Change nothing in Linear or in the folder without that answer.
9. **After the merge, name your models.** Ask the user which models and effort levels their agents
   may use, and write them in `skills/roles/officers/ticket-captain/resources/roster.md`.
   Captains choose from that page. GAP(roster): the page still holds `{roster_placeholder}`.
10. **After the merge, update coverage commands.** Skip this step if the project doesn't use
    `dydo gap-check` or keep a copy of `gap_check.py`.
    - Replace `gate coverage` with `report coverage` in `testing.runner` in `dydo.json`, in scripts
     and in CI, keeping any `--stack` argument. The old form still works in 4.0.0 and prints a
     notice.
    - Replace an unedited copy of `gap_check.py` with the new
     `dydo/reference/gap-check.example.py` from dydo's repository. In an edited copy, merge the
     `report coverage` part by hand.
    - A coverage run now fails only when its own tests fail or it writes no report. Remove a CI step
     that relied on it to enforce a percentage, and run `gate static` where the complexity and
     parameter limits must hold.
11. **After activation, commit the new hooks.** `.claude/settings.json`, `.codex/hooks.json` and
    `.codex/rules/dydo.rules` change. With Codex, the user reopens the project and trusts the
    changed hooks. Until then Codex runs without the guard.
12. **After activation, refresh two warnings in `dydo.json`.** `dydo adopt` doesn't change a warning
    that is already there, so a project from 3.6.0 keeps the old install warning, which misses
    `dotnet package add` and stops some harmless restores. For the install warning and the one about
    documents outside `dydo/`, compare `pattern` with the `dydo.json` of the updater's reference
    install. Where the project still has the old default, show the user the new `pattern`. The user
    pastes it in, or opens the file for the agent with `dydo guard lift 30 dydo.json`. Leave a
    pattern the project changed.
13. **Clean up the shell profile.** `dydo init` now adds its completion lines once, even
    when several run together. Older versions could add them many times, which slows every new
    shell. If the user's profile holds more than one `# dydo shell completions` block, show them the
    count and ask before removing the extra ones.
14. **Before the first `dydo merge`,** ask the user to set `LINEAR_API_KEY` where their agents run,
    if they use `dydo merge`. Without it every merge is refused. Check too that `git --version` is
    2.40 or later there. Pull requests already open need a PASS line that ends with
    `; review <Review ticket>`.
15. **Decide whether agents may merge into the default branch.** Ask the user. Without a
    `guardPaths` list in `dydo.json` on that branch, nothing lands there without their click, as
    before. To turn it on, the user adds the list: the paths whose change must wait for them, such
    as CI workflows, the files that wire the guard, the scripts their checks run, and database
    migrations. Every entry must match a file on that branch, or `dydo merge` lands nothing there.
    `dydo/reference/dydo-merge-into-master.md` has the rules.
16. **In Linear, retire three statuses.** Ask the workspace owner to delete the ticket statuses
    `Implementing`, `In Review` and `Ready to Merge`, after moving any open ticket in them to
    `In Progress`. The updater keeps and reports statuses only the project has, so it leaves this to
    the owner. Keep only `FutureFeature`, `Backlog`, `Todo`, `In Progress`, `Done`, `Canceled` and
    `Duplicate`, in that order. Keep Sub-issue auto-close off.

    GAP(DYD-2862): the captain skill still sets `In Review` when a change is ready.
    GAP(DYD-1076): Getting Started still says to keep the three statuses until dydo ships.
17. **In Linear, add the new labels, with the user's OK.** Add `Review` and `Wayfinding` to the
    `Type` group. Add a `Scope` group with `Leaf evidence check`, `Ticket review`,
    `Feature / Milestone` and `Inquisition`. Put `Merge` and the old `Inquisition` Type on no new
    ticket. Old tickets keep them. After the manual rename below, create whichever of the Linear
    projects `Papercuts` and `CI findings` the team still lacks, also with the user's OK.

### Manual renames

1. Papercuts project. A team with no `Agent friction` Linear project skips this step. Otherwise,
   ask the user's OK for the two Linear changes below, on the team of this repository, before
   making either. Make only the changes the user approves, and list each other one for the user
   as pending, unmade.
   - Rename the `Agent friction` project to `Papercuts`. The `papercut` skill finds the project
     by that name; until the rename, agents put their papercuts in their final report instead.
   - In its description, replace the filing rule with: "Load the `papercut` skill
     (`skills/productivity/papercut/SKILL.md`) and follow it. The skill owns the filing rule; this
     description does not repeat it."

### Merge normalisations

None. The renamed skills and pages have new text, so no word-for-word replacement fits them.

## Files Changed

GAP(DYD-1076): the list by area, once the last feature is in.

## Related

- [Coverage is a metric](../2026-12-09/dyd-2355-coverage-metric.md)
- [File token limit](../2026-12-17/dyd-342-file-token-limit.md)
- [Install warning](../2026-12-22/dyd-3270-install-warning-command-arguments.md)
- [Survey board](../2026-12-23/dyd-1374-survey-board.md)
- [Skill tests stay upstream](../2026-11-10/dyd-968-skill-tests-stay-upstream.md)
- [dydo 3.6.0](../2026-10-29/dydo-3-6-0-severities-walkthroughs-inquisition-proof.md)
- [Changelog](../../_changelog.md) - Releases and the Upgrade steps rule
