# Change

Your ticket's result is a change. Build it by `/implement`.

**Before your first edit**

Check that:

- You are in the worktree assigned to you.
- You are on the branch your brief names.
- The base commit your brief names is an ancestor of HEAD.
- The working tree is clean.

On a mismatch, change nothing. Record it on your ticket and end with `handed back <KEY>: <the mismatch>`.

**What you owe**

- The change, on your ticket's branch, inside the paths it owns.
- Each commit named `<KEY>: <what>`.
- Every required check green. Never weaken or skip a check to make it pass.
- On your ticket, the final commit's SHA and the proof that the change works. Record what you ran and what it showed. For platform-dependent behaviour, include proof from each supported platform.

**A call while you build**

- **You believe a check is wrong.** Record your claim and evidence on your ticket. A fresh reviewer rules on it. If you dispute the ruling, take it to `/council` by Judge.
- **Any other call outside your authority.** Go by [Ask](ask.md).

**Make it mergeable**

1. Bring your branch up to date with the target your brief names, and resolve any conflict by `/implement`'s Conflict.
2. Run the gates your brief names.
   **For wiring**, return the proved head to your officer with `ready <KEY>: <head SHA>`. Leave the ticket open and stop.
3. Otherwise, open a PR. Put the ticket key in the title and use `/pr` for the body. Attach the PR link to your ticket.
4. Keep your ticket In Progress, and end with `ready <KEY>: <head SHA>`. Your officer opens the review and oversees the merge.

**When the change comes back**

- **A failed review.** Your officer replans for fundamental problems, new requirements or missing prerequisites. Fix each blocker returned for repair. Set its Bug In Progress when you start, and Done once your proof ran on the fixed head. Each fix commit carries its Bug's key. If a fix needs a change outside your ticket, leave that Bug open and end with `handed back <KEY>: <Bug's key>, outside my ticket`.
- **Shoulds.** Only blockers hold up the merge. You may fix a should now if it's quick, cheap and fits the change. Consider whether later work will resolve it or let you fix several related issues together.
- **A disputed severity.** Check the finding against its source. If you disagree, leave it unfixed, write your evidence on the Bug and take it to `/council` by Judge. Your officer records the ruling.
- **A merge conflict.** Resolve it by `/implement`'s Conflict and record both sides' intent and how you resolved each hunk on your ticket.
- **A failed gate.** Diagnose and repair the failure the change caused.

Then make the change mergeable again.
