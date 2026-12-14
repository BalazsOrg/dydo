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
   **For wiring**, stop here. Return the proved head to your officer with `ready <KEY>: <head SHA>`. Leave the ticket open for the containing merge.
3. **For a separate PR**, open it with your ticket's key in its title and its body by `/pr`.
4. Set your ticket In Review, and end with `ready <KEY>: <head SHA>`. Your officer opens the review and merges.

**When the change comes back**

Set your ticket In Progress again.

- **A failed review.** Fix every blocker from that round. Each fix commit carries its Bug's key.
- **Shoulds.** Only blockers hold up the merge. You may fix a should now if it's quick, cheap and fits the change. Consider whether later work will resolve it or let you fix several related issues together.
- **A disputed severity.** Check the finding against its source. If you disagree, leave it unfixed and write your evidence on the Bug. Your officer records any change of severity and its reason.
- **A merge conflict.** Resolve it by `/implement`'s Conflict and record each hunk's intent on your ticket.
- **A failed gate.** Diagnose and repair the failure the change caused.

Then make the change mergeable again.
