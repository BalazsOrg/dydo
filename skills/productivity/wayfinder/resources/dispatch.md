# Dispatch

Before each action, including a record update or retry, re-read the affected tickets by
“Holds” in `/wayfinder`. Check current ownership, scope, refusal and authority at the point
of use. Leave held work untouched. Record only non-sensitive references.

1. An authorised parent owns dispatch until explicit handoff. Native children cannot use
   `delegate_task`. Report `parent_not_active` to the dispatcher. Failure alone warrants no prompt or retry.
2. Check ticket and host for pending, active and completed work by Project, ticket and candidate.
   Across Reviews use the judged ticket, plus round and role. Dispatch each required role once.
   Route envoys by “HITL queue” in `/wayfinder`. A pending launch reserves the entire HITL turn.
   Match wrapper members by need. A prior session covers only the needs it settled.
3. Non-owners link to the owner's work or request, or notify the owner if neither exists, then stop.
4. As owner, reconcile each pending launch or wake by “Attempts” below before further action
   on that work. Follow active work and reconcile completed results by [Delivery](delivery.md).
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
- Before submission record a unique pending attempt with owner, scope and event on the
  ticket. Link each wake to its original assignment with a distinct attempt reference.
  For Reviews retain judged work, candidate, round, role, scope and assigned level
  from the brief with each attempt, including authorised changes.
  For a ticketless coordinator wake use an authorised Project or host record.
- Without a durable record stop. Submit the reference for host lookup where supported.
  Record the outcome and any host ID against that attempt.
- On restart, repeated event or lost reply, reconcile the exact attempt first. Acceptance of the assignment
  or a previous wake proves nothing about this wake. Reuse an accepted attempt and check its
  progress. If lookup is unsupported or uncertain, leave it pending and stop for that work.
  Only after proof of non-acceptance and nothing in flight may you return to “Dispatch” for
  a new attempt. An empty list proves neither. Refusals stay stopped.
