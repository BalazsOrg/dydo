# One envoy at a time

Only the Project coordinator holds the HITL turn. Apply “Holds” and “One dispatcher”
in `/wayfinder` before each action. A reserved or uncertain turn blocks all new envoys,
including replacements. Keep eligible AFK work moving.

## Reconcile

1. On startup, every wake and tick, and before any envoy dispatch, check the Project
   plan, ticket attempts and host history across the whole queue. Include earlier turns
   even if the ticket or wrapper is now held, closed, missing from the queue or outranked.
2. Match every reservation and envoy attempt in both directions. Include attempts
   without a plan entry. If acceptance is uncertain or submission still in flight, keep the turn
   reserved. A missing reply or empty host list cannot free it.
3. If the host never accepted the attempt and nothing remains in flight, record that
   proof and free the turn. Leave refused actions stopped.
4. For an accepted envoy, follow that thread. Send changes for its ticket through
   dispatcher updates while active. Keep the turn until you verify both its report
   on the ticket and the user's closure of that thread. Record both references in the
   plan before freeing the turn. A hold or change in rank never frees it.

## Reserve

1. When all prior turns are clear, rank eligible needs again by “4. Route out every
   judgement”. Check the head ticket, outstanding members, candidate and authority.
   For a landing Walkthrough, verify [eligibility for this candidate](landing-walkthrough.md).
2. Before submitting, reserve the whole turn in the Project plan with the ticket key
   and the same unique pending reference you record on the ticket by “Attempts” in
   `/wayfinder`'s Dispatch resource. Use only non-sensitive references.
3. Immediately before submission recheck [Eligibility](envoy-brief.md), including
   linked research and councils. Confirm both records, your sole reservation and
   the exact eligible scope. On change or conflict stop and reconcile before reranking.
4. Launch the envoy once in a fresh top-level thread with `t3_thread_launch`. Pass the pending
   reference as `clientRequestId` and the brief as `message`. For a Prototype,
   use `workspaceStrategy` with `type: "worktree"`, `branch: "prototype/<name>"` and the assigned
   `baseRef` (otherwise the default branch). Link the response to the attempt.
   After interruption or a lost reply, return to “Reconcile” before considering another launch.
