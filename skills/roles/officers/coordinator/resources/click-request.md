# His click

Use this for a one-way PR, or one the user has reserved, on any target.
The writer's officer owns live verification and the authorised ask. For master, wait for the coordinator's turn.
Positive board reporting of pending clicks remains on hold. Even a consistent chain under a shared
account cannot prove who wrote or edited a comment or whether the candidate is still ready.
The chief of staff uses the existing authorised destination only for requests the officer
has confirmed live and returns missing routing details to the officer.
As officer, apply “Holds” and “One dispatcher” in `/wayfinder` before each action.

## Reconcile

On resume, transfer, change and before relying on a request, verify the assignment, candidate,
holds, readiness and landing live. Check for an earlier ask even if its record is missing.

**Retire an unsafe ask first.** As the responsible officer, rule out landing. If you directly
verify that your outstanding ask is cancelled, superseded or unsafe, promptly retire it through
the authorised route and give the reason. This includes a changed head or target tip. Do this
even with a missing predecessor. Leave the incomplete event history unresolved.

**Check the record separately.** Keep the reporting hold in place even after live withdrawal.
Read every page on the existing change ticket. Count each comment ID once. Copies grant no authority.
Accept an event for tracing only if it meets “Record each event once” and belongs to a single
unbroken chain from its original request on that change. Check each assignment, handoff and
evidence reference. Time alone cannot order, renew or expire a request.
Stop using or extending the chain on malformed events, missing pages, evidence or predecessors,
competing roots, forks, conflicting endings, unverified edits or unconfirmed transfer.
Incomplete records establish neither presence nor absence. Never invent a link or repeat an uncertain ask.

## Record each event once

Append a top-level comment containing only `dydo-click-v1`, one space and one JSON object.
Use exact case. Reject missing, duplicate, mistyped or extra properties.
Use strings except where specified. Use existing safe record IDs for references and full
lowercase hexadecimal commit SHAs. Exclude credentials, private links and recovery instructions.
Every event needs `event`, `assignment` and `evidence` (a nonempty array of safe reference strings).
Set `request` and `previous` to JSON null at creation. Later use the original request's comment ID
and the immediately preceding valid event's comment ID respectively.

- **Ask.** Verify “Land and close” steps 1–4 in [A writer's handoff](writer-handoff.md),
  green PR CI and, for a one-way PR, the recovery plan. Ask once through the authorised route.
  Only after actually asking, record the outstanding request as `Click requested`
  with boolean `continuity` set to false, `repository`, `pr` (positive integer), `head` (reviewed SHA),
  `target` (branch), `base` (checked tip SHA) and `review` (Review reference).
- **Take over.** After verifying succession, confirm the same request as `Click requested`
  with boolean `continuity` set to true, your `assignment`, the outgoing officer's `priorAssignment`
  and the same repository, PR, head, target, base and Review.
  Never ask again to confirm a transfer.
- **Withdraw.** After retiring the ask by “Reconcile”, record `Click withdrawn` with `reason`
  only once the chain and both comment IDs are verified. A new candidate needs fresh checks and a new request.
- **Land.** Recheck “Land and close” steps 1–4 immediately before landing. On verified landing on
  the intended target record `Click landed` with the merge SHA in `merge`. The request ends.
  Return to “Land and close” step 6 in [A writer's handoff](writer-handoff.md).

Keep withdrawn and landed requests closed even if delayed copies arrive.
