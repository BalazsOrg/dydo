# His click

The writer's officer owns the request on the existing change ticket.
The chief of staff uses confirmed requests and returns missing routing details to that officer.
When you are the officer, apply “Holds” and “One dispatcher” in `/wayfinder` before each action.

## Reconcile

On resume, transfer, change and before relying on a request, recheck the assignment,
candidate, holds, readiness and actual landing. Check the target again immediately before landing.
Follow the original request and its explicit references. Time alone never renews or expires it.
A board entry, comment, PASS or green CI alone proves neither authorship nor current readiness.
Check for an earlier ask even if its record is missing. On uncertainty stop without asking again
or claiming a confirmed request.

## Record each event once

Append a top-level comment containing only `dydo-click-v1`, one space and one JSON object.
Include `event`, `assignment` and a nonempty `evidence` array of safe references.
Set `request` and `previous` to null at creation. Then use the original request's comment ID
and the immediately preceding accepted event's comment ID respectively.
Keep credentials, private links and recovery instructions out of the record.

- **Ask.** On your turn verify the gates in “Land and close” in [A writer's handoff](writer-handoff.md),
  the recovery plan and green PR CI. Ask once through the authorised route.
  Only after actually asking, record the outstanding request as `Click requested`
  with `continuity: false`, `repository`, `pr`, `head`, `target`, `base` and `review`.
  Use the PR number, reviewed head SHA, target branch, checked tip SHA and Review reference.
  Use full lowercase commit SHAs.
- **Take over.** After verifying succession, confirm the same request as `Click requested`
  with `continuity: true`, your assignment, `priorAssignment` and unchanged candidate fields.
  Never ask again to confirm a transfer.
- **Withdraw.** For a cancelled, superseded or unsafe request, retire the ask promptly.
  Record `Click withdrawn` with `reason`. A new candidate needs fresh checks and a new request.
- **Land.** On verified landing on the intended target record `Click landed` with the merge SHA
  in `merge`. The request ends. Return to “Land and close” in [A writer's handoff](writer-handoff.md).

Keep withdrawn and landed requests closed even if delayed copies arrive.
