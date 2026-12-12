# Dispatch and delivery

Before each action, including a record update or retry, re-read the affected tickets by
“Holds” in `/wayfinder`. Check current ownership, scope, refusal and authority at the point
of use. Leave held work untouched. Record only non-sensitive references.

## Dispatch

1. An authorised parent owns dispatch until explicit handoff. Native children cannot use
   `delegate_task`. Report `parent_not_active` to the dispatcher. Failure alone warrants no prompt or retry.
2. Check ticket and host for pending, active and completed work by Project, ticket and candidate.
   Across Reviews use the judged ticket, plus round and role. Dispatch each required role once.
   For a wrapper, match each member and need within it. A prior session covers only the work
   it actually settled. Follow an open envoy through its coordinator.
3. Non-owners link to the owner's work or request, or notify the owner if neither exists, then stop.
4. As owner, reconcile each pending launch or wake by “Attempts” below before further action
   on that work. Follow active work and reconcile completed results by “Delivery”.
5. Before dispatch, resume or any restricted action, check for refusal and current authority
   at the point of use. Never retry a refusal or switch owners to evade it. Reject expired,
   out-of-scope or relayed consent. If the host cannot use approval, keep the hold and report
   only a verified step the user alone can take. Never ask again for that decision.
6. Proceed if authorised. Otherwise only the owner requests permission and waits. Reuse pending
   requests or name the restriction and group known steps for one outcome in one scoped request.
   Keep required consents separate. Use host approval or a direct reply accepted there.
7. Submit only missing work by “Attempts”. Include the recipient instructions in “One dispatcher”.

## Attempts

- Before a launch or same-thread wake, look up the triggering event in the existing records.
  Match the existing assignment, thread and specific release, stop, level raise or other event.
  Repeated observation of one event is the same request. A later event needs its own check.
- Before submission, record a unique pending attempt with the owner, scope and event on the
  ticket. For a wake, link it to the original assignment. Keep the two references distinct.
  For a ticketless coordinator wake use the existing authorised Project or host record.
  If you cannot record the attempt durably, stop before submission.
- Include the attempt reference in the submission for host lookup where supported. Record
  the outcome and any host ID against that attempt.
- On restart, repeated event or lost reply, reconcile the exact attempt first. Acceptance of the assignment
  or a previous wake proves nothing about this wake. Reuse an accepted attempt and check its
  progress. If lookup is unsupported or uncertain, leave it pending and stop for that work.
  Only after proof of non-acceptance and nothing in flight may you return to “Dispatch” for
  a new attempt. An empty list proves neither. Refusals stay stopped.

## Delivery

Use this for each result and each hop of a liveness finding. A handoff is separate from
the officer's recovery action. If delivery wakes a thread, also apply “Attempts”. Record
one attempt for that send and check both host acceptance and destination receipt.

1. Before sending and on every resume, match the item, sending role and destination against
   the durable sending record and destination receipts or history. Check that the item is
   still needed and the destination still responsible for this step before sending.
   - For a result, use its existing commit or verdict comment and destination on the ticket.
   - For a finding, use the ticket, affected thread and original quiet period. Reuse that
     identity across ticks, holds and officer restarts. Track each destination separately.
     Use an existing authorised ticket or host record discoverable by both officers and their
     successors. Leave the outcome to the immediate officer.
2. If delivered, complete any missing receipt reference and stop. After interruption, send
   only on proof the item neither arrived nor remains in flight. If uncertain, keep delivery
   pending and seek confirmation without resending. A missing receipt proves nothing.
3. Before sending, record a unique pending delivery reference with the item and destination.
   Reuse it on recovery. Link any wake attempt to that delivery. If no suitable durable
   record is available, stop before sending.
4. Immediately before every send, including the first, recheck holds and apply steps 5 and 6
   of “Dispatch” for this item and destination. Launch approval alone cannot authorise delivery.
   Include the delivery reference, verify receipt and record its reference.

## Incoming findings

On receipt, startup and each wake or tick, check incoming host history and the handoff
references in existing records for your role. Include findings absent from the current survey.
A receipt proves arrival only. Follow each finding to its next durable step.

1. Match the finding and destination to the incoming message or receipt. If arrival is
   uncertain, leave it pending for reconciliation by “Delivery”. Never infer arrival from
   a pending send or resend just because a receipt is missing.
2. Recheck holds, ownership and current ticket and host evidence. Leave held findings
   discoverable for release. Skip obsolete findings and reconcile any completed work.
3. If an onward attempt exists, reconcile it by “Delivery”. If the officer already recorded
   the outcome, check for unfinished recovery. Otherwise handle the received finding now.
   The chief routes through the Project coordinator. Other officers continue at the ticket
   history check in “Recover a ticket” in `/coordinator`. Keep the incoming reference until
   the onward delivery record or the outcome comment exists.
