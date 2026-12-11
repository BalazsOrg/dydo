# Change

Your ticket's result is a change. Build it by `/implement`.

**Before your first edit**

Check that you are in the worktree your brief names, that HEAD is on the branch it names, that its base is an ancestor of HEAD, and that the tree is clean. On a mismatch, change nothing: write it on your ticket and end with `handed back <KEY>: <the mismatch>`.

**What you owe**

- The change, on your ticket's branch, inside the paths it owns.
- Each commit named `<KEY>: <what>`.
- On the ticket: your last commit's SHA and your proof, what you ran and what it showed.

**A call while you build**

- A check you believe is wrong, such as a mutant you claim is equivalent: write your claim and evidence on your ticket. A fresh reviewer rules on it, never you. A ruling you dispute goes to `/council` to judge.
- Any other call, such as a conflict hunk neither side decided: go by [Ask](ask.md).

**Make it mergeable**

1. Bring your branch up to date with the target your brief names, and resolve any conflict by `/implement`'s Conflict.
2. Run the gates your brief names.
3. Open the pull request, with your ticket's key in its title and its body by `/pr`.
4. Set your ticket In Review, and end with `ready <KEY>: <head SHA>`. Your officer opens the review and merges; the ticket is Done when the change is merged.

**It comes back**

Your ticket goes back In Progress when the review fails or the merge no longer goes clean.

- Blockers: each is a Bug under your ticket. Fix every Bug from that round, and nothing else; each fix commit carries its Bug's key. A severity you dispute is not fixed: write it on the Bug with your evidence, and your officer records the change and its reason.
- A conflict: resolve it by `/implement`'s Conflict, and write each hunk's intent on your ticket.

Then make it mergeable again.
