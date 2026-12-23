# Delivery

Use this for a key, result or one handoff of a [liveness finding](findings.md).
Before sending a Question answer or its blockers apply “Before using an answer”
in [Question returns](question-return.md). Stop on pending evidence.
Before each action, including a record update, apply “Holds” in `/wayfinder` and check
scope, ownership and current authority. Keep only non-sensitive references.

## Reconcile

1. Before sending and on every resume, match the item, sending role and destination to
   the durable sending record and destination receipts or history.
   - Match a commit, verdict, blocker or resolution comment to its destination on the ticket.
   - For a finding, use the same finding identity across handoffs. Keep each destination's
     delivery separate in an authorised ticket or host record both officers and their
     successors can find.
2. If delivered, fill in any missing receipt reference and end that send. Keep the receipt
   as history even after an ownership change. It proves arrival only.
3. After interruption, require proof that this delivery neither arrived nor remains in
   flight before trying again. If uncertain, keep it pending and seek confirmation without
   resending. A missing receipt proves nothing. Never send to a former owner.

Return the status of each finding handoff to [Liveness findings](findings.md), including
delivered and superseded routes. Only send when the current route still needs delivery.

## Send

1. For a needed send to the current destination, record a unique pending reference with
   the item and destination before sending. Reuse it on recovery. Stop before sending
   if no suitable durable record is available.
2. Immediately before each send, including the first, recheck holds, need and destination.
   For a `his-call` queue handoff require [council readiness](council-readiness.md).
   Return keys to askers independently.
   Apply steps 5 and 6 of [Dispatch](dispatch.md) to this item and destination. Launch
   approval alone cannot authorise delivery. If delivery wakes a thread, also follow
   “Attempts” there. Link one wake attempt to that delivery and send once.
3. Include the delivery reference, verify receipt and record its reference. For a wake,
   also reconcile host acceptance of that attempt.
