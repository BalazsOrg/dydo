# Prepare the landing Walkthrough

As coordinator, check the existing Walkthrough ticket on each candidate change,
restart and release, and before queuing or dispatching. Apply “Holds” and “One
dispatcher” in `/wayfinder` before each action. Never reopen a Review.

1. Verify the current head SHA, proposed tree and matching merge-review PASS by
   “5. Pace merges and the landing”. Match that candidate to the Walkthrough history,
   host attempts, reports and verdicts. Follow pending or active work. A current,
   verified acceptance needs no new tour. Leave uncertain work pending.
2. For a new candidate, [reconcile the whole HITL turn](envoy-turn.md). For a prior
   assignment, separately verify the envoy's report, the user's closure of its
   thread and the end of that assignment. A drift report without a verdict counts
   only as a report. In Progress alone proves neither activity nor an ended assignment.
3. Before any transition, rule out active, pending or uncertain work for either
   candidate. Stop on a hold, cancellation, duplicate or unclear ownership. Check
   authority to release the ended assignment and reset the ticket. If it lies
   elsewhere, route the transition to that owner and wait. Never assume authority.
4. For an earlier Done tour or an ended tour still In Progress, the authorised owner
   restores the same Walkthrough ticket. Preserve the old thread, report, closure,
   pins, PASS and verdict if any. Record the ended assignment and next SHA, tree
   and PASS link together. Clear only that ended assignment and set the ticket Todo.
   Never mark an interrupted tour Done to do this.
5. On restart match any assignments by reference and candidate. Recheck steps 1–3
   before each update. Complete only missing scope, assignment or status changes,
   even if the new pins are already recorded. Never reset a new holder. Confirm the
   same ticket is open, unblocked and free before sending it through the HITL queue.
6. At its turn reserve a fresh envoy by “4. Route out every judgement”. Include
   `/walkthrough`, the new pins and PASS link. The new captain starts and closes
   its own step. Require fresh acceptance by “5. Pace merges and the landing”.
