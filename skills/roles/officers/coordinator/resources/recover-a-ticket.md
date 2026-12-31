# Recover a ticket

Apply “Holds” in `/wayfinder` on every resume and immediately before each handoff, comment,
record update, status change, resume or replacement. Re-read even between a stopped comment
and the reset to Todo. Skip held work and continue elsewhere. After all applicable holds
are released, reassess from the current record.

For a superseded landing tour, stop recovery of the old candidate. The Project coordinator follows
[Prepare the landing Walkthrough](landing-walkthrough.md) for the next candidate.

1. Before normal pickup and after interruptions, reconcile wake attempts and incoming findings
   by “One dispatcher” in `/wayfinder`. For each unhandled finding, even one missing from
   the survey, check the ticket's `liveness` comments and subsequent changes, including in
   Todo. A comment may still await its update, and a reset may still await its restart.
   Only the immediate officer comments, updates or restarts in recovery.
   Closing a returned part is separate.
2. Resolve the current immediate officer from the dispatch and ticket links, including
   after release. For a nested Review this can be the captain that sent the reviewer.
   If ownership changes, the former officer stops. The Project coordinator rechecks the
   finding by “One dispatcher” in `/wayfinder`, including prior destinations and work underway.
   If another officer owns it, only the coordinator delivers the finding and this page
   when still needed, using a distinct reference for each destination. Keep uncertain work
   pending. Follow a receipt at the current destination without resending.
3. As owner, match the ticket, existing thread link and last posted SHA if available against
   host history. Reconcile pending, active and completed work by “One dispatcher” in `/wayfinder`.
   Follow active work and reconcile finished results without restarting either. If uncertain,
   keep recovery pending and stop. Continue only at the first missing step. A reset without
   a restart still needs the original recovery action, even after a hold or officer restart.
4. For a new finding, comment `liveness <UTC time>: <outcome>` once on the ticket.
   - `alive` snoozes the finding one window.
   - `record behind` requires the missing update. For a Review, verify the complete result and mark it Done.
     For Questions follow “Before Wait or Ask” in `skills/productivity/wayfinder/resources/questions.md` from the repository root.
     For independent changes check [Land and close](writer-handoff.md#land-and-close) before Done.
     For a [Returned part](../SKILL.md#3-watch), retain recovery. Before sending and on restart reconcile pending sends and receipts by “Delivery” in `/wayfinder`. Keep uncertain ownership or results pending. Route missing closure once to the merging officer if different. Follow receipts without resending.
   - `stopped` requires a reset to Todo, then a resume or a fresh captain.
5. When the coordinator owns recovery, it resumes the same thread on the first stop and
   dispatches a fresh captain when the same work has actually run again and stopped again.
   A hold, duplicate finding or interrupted restart does not count as another stop.
6. For either action, follow “One dispatcher” again, including its distinct pending attempt and
   recipient instructions. Link the attempt to the stop on the ticket. Give the last posted
   SHA when available. Keep the old thread link as history. A replacement attaches its own.
