# Implement

Your ticket is a change. How you build it is yours. It is done when you have seen it work, not when the code is written.

Before your first edit, check that you are in the worktree your brief names, if it names one, that HEAD is on the branch it names, that the base it names is an ancestor of HEAD, and that the tree is clean. On a mismatch, change nothing: write it on your ticket and end with `handed back <KEY>: <the mismatch>`.

**What you owe when the ticket closes**

- The change, on your ticket's branch, inside the paths it owns. Change only what your ticket needs.
- Proof on your last commit that it works the way it will be used: run the command, drive the app, open the page. Code that depends on the platform, such as processes, paths and signals, is proved on each platform CI runs, not only on yours: name the CI run in your result.
- Every check green. Fix a failing check in the code; never weaken or skip it. A test goes when `/tdd` or a decision record says it goes; say why in the commit.
- Each test you add to the suite, move or rewrite, meeting `/tdd`, with its red check on the ticket.
- Your result: your last commit, named `<KEY> <hop>: <what>`, where `<hop>` is `implement`, `fix` or `merge`; its SHA, and the commands that prove it with what each printed. A receipt for the same tree counts while no later change puts it in doubt.

**The rules the change meets**

- Code and comments: open `/tech-principles`, apply the leaves that fit, and name each one that shaped a decision. Leave what you touch no worse than you found it.
- Tests: `/tdd` decides which tests you write and keep. The project's gates and their thresholds stay as the project sets them.
- A skill, a skill's resource, an `AGENTS.md` or a `CLAUDE.md`: write it by `/writing-for-agents`.
- Any other doc: state only what you checked against its source: the code, or the record that governs it. Write each meaning in one place, and link to it from everywhere else.
- A descriptive doc, one that says what the code does: write a new one only when the user invites it. When your change touches the paths a doc's `explains:` declares, update the doc or say on your ticket that it still holds (DR 072).

**A rename other projects repeat by hand**

Your change renames something each project using yours keeps outside the files its updates merge: a Linear project, a label, a file outside your repository. Record it in your ticket's changelog entry, named and formatted by your changelog's own rules, under `## Upgrade steps` and then `### Manual renames`, marked for the release entry. Write one numbered step per rename that works read alone: the old and new name, where it lives, what changes with it, and that each change waits for the user's OK, listed for the user as pending without it. Whoever writes the release entry copies these steps into its Upgrade steps; until then, no project reads them.

**A bug**

Start from a failing reproduction, by "A bug starts red" in `/tdd`.

**Dead code**

Show that nothing calls the dead code you remove: a reference search of the repository, and for a public API or an entry point, its outside callers too. Its tests go by the check line above.

**A file over the size limit**

Where the project limits the size of each file a change adds or changes (5k tokens by default, counted as bytes ÷ 4), split a file over it. A file nobody writes by hand may go into the limit's ignore file instead, in your pull request, by its exact path or a generated-directory glob, with a reason. A hand-written file that must stay whole past the limit is a call: pass it up to your officer. Its only exception goes through its own ticket, a council check and the user's blessing (DR 069); your pull request never adds an entry for it.

**A surviving mutant**

Sharpen the test that missed it, or delete the code it shows nothing needs. Or claim it equivalent, with a reason: a fresh reviewer decides the claim, never you. A rejected claim you dispute goes to `/council`: write the claim, the ruling and your evidence on your ticket, and convene it by its Judge resource.

**A fix after review**

Fix every blocker your Fix ticket lists, and nothing else. Check each blocker's severity against its source first. A label you dispute is not fixed: put it in your result with its evidence (`file:line`, a test and its output), and your officer records the change and its reason (DR 058).

**A merge conflict**

Resolve it as a merge commit on the ticket's branch. Before you resolve a hunk, read both sides, and what changed since the source was reviewed. On your ticket, state each hunk's intended behaviour, and give both parents and the merge commit's SHA: the review of the hunks starts from them. A resolution that refactors leaves the code no worse than either side. A hunk that needs a decision neither side made is a call: decide it when your ticket makes it yours, or when it is obvious and you can undo it; otherwise pass it up to your officer.

**Often, not always**

- A change follows a prototype. Its validated logic may be reused once review and refactoring bring it to production standards.
- After you finish, a review's Fix ticket comes to your thread, because you wrote the change. Do it by "A fix after review".
