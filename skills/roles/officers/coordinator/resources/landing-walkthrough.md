# Prepare the landing Walkthrough

As coordinator, check the existing Walkthrough ticket on each candidate change,
restart and release, and before queuing or dispatching. Apply “Holds” and “One
dispatcher” in `/wayfinder` before each action. Never reopen a Review.

1. Verify the current head SHA, proposed tree and matching merge-review PASS by
   “5. Pace merges and the landing”. Match that candidate to the Walkthrough history,
   host attempts, reports and verdicts. Follow pending or active work. A current,
   verified acceptance needs no new tour. Leave uncertain work pending.
2. For a new candidate, [reconcile the whole HITL turn](envoy-turn.md). Wait for the
   previous envoy's report and the user's closure of its thread. Check the old
   assignment has ended. Preserve its thread, report, pins, PASS and verdict.
3. If the Walkthrough is Done for an earlier candidate, check your authority to reopen
   it and release the old assignment. If it lies elsewhere, route the transition to
   its authorised owner and wait. Stop on unclear authority, a live holder, cancellation,
   duplicate or hold. The authorised owner records the new SHA, tree and PASS link as
   the next scope, clears the ended assignment and restores the same ticket to Todo.
4. After interruption reconcile the recorded scope, status and ownership separately.
   Complete only missing steps. Confirm the same ticket is open, eligible, unblocked
   and free for the new assignment before sending it through the HITL queue.
5. At its turn reserve a fresh envoy by “4. Route out every judgement”. Include
   `/walkthrough`, the new pins and PASS link. The new captain starts and closes
   its own step. Require fresh acceptance by “5. Pace merges and the landing”.
