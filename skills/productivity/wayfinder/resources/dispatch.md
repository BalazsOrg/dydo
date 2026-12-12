# Dispatch and delivery

Before each action, including a record update or retry, re-read the affected tickets by
“Holds” in `/wayfinder`. Check current ownership, scope, refusal and authority at the point
of use. Leave held work untouched. Record only non-sensitive references.

## Dispatch

1. An authorised parent owns dispatch until explicit handoff. Native children cannot use
   `delegate_task`. Report `parent_not_active` to the dispatcher. Failure alone warrants no prompt or retry.
2. Check ticket and host for pending, active and completed work by Project, ticket and candidate.
   Across Reviews use the judged ticket, plus round and role. Dispatch each required role once.
3. Non-owners link to the owner's work or request, or notify the owner if neither exists, then stop.
4. As owner, follow active work and reconcile results below. Look up pending launches by reference
   even after lost replies. Record and reuse accepted jobs. If unsupported or uncertain, stay pending
   and stop. Resubmit only on proof of non-acceptance and nothing in flight. An empty list proves neither.
5. Before dispatch, resume or any restricted action, check for refusal and current authority
   at the point of use. Never retry a refusal or switch owners to evade it. Reject expired,
   out-of-scope or relayed consent. If the host cannot use approval, keep the hold and report
   only a verified step the user alone can take. Never ask again for that decision.
6. Proceed if authorised. Otherwise only the owner requests permission and waits. Reuse pending
   requests or name the restriction and group known steps for one outcome in one scoped request.
   Keep required consents separate. Use host approval or a direct reply accepted there.
7. For missing work only, record owner, scope and unique pending reference on the ticket before
   submission. Link each wake to the existing assignment. Include the pending reference for
   host lookup where supported. Record the outcome and any job ID against it.

## Delivery

Use this for each result and each hop of a liveness finding. A handoff is a separate
delivery from the officer's recovery action.

1. Before sending and on every resume, match the item, sending role and destination against
   the durable sending record and destination receipts or history. Check that the item is
   still needed and the destination still responsible for this step before sending.
   - For a result, use its existing commit or verdict comment and destination on the ticket.
   - For a finding, use the ticket, affected thread and original quiet period. Reuse that
     identity across ticks, holds and officer restarts. Track each destination separately in an
     authorised record the next sender can read. Leave the outcome to the immediate officer.
2. If delivered, complete any missing receipt reference and stop. After interruption, send
   only on proof the item neither arrived nor remains in flight. If uncertain, keep delivery
   pending and seek confirmation without resending. A missing receipt proves nothing.
3. Before sending, record a unique pending reference with the item and destination in that
   record. Reuse it on recovery. If no durable record is available, stop before sending.
4. Immediately before every send, including the first, recheck holds and apply steps 5 and 6
   of “Dispatch” for this item and destination. Launch approval alone cannot authorise delivery.
   Include the reference, verify receipt and record its reference.
