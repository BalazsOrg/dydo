# Liveness findings

On receipt, startup, each wake or tick and after release, check incoming host history and
existing handoff records for your role. Include outgoing findings already delivered, even
with an empty survey. Track the ticket, affected thread and original quiet period across
holds, restarts and ownership changes. Keep the finding discoverable through its outcome
and any unfinished recovery, or until evidence shows it is obsolete.

1. Apply “Holds” in `/wayfinder` before each action. Leave held work untouched for release.
   Match incoming findings to messages or receipts. A pending send alone proves no arrival.
   If arrival is unclear, leave it pending for reconciliation without acting on it.
2. Re-read the ticket, dispatch links and host history. Resolve the current immediate officer.
   Check for a matching outcome, recovery underway, completed work or a superseded finding.
   Follow recovery already underway without forwarding again. Stop for a completed
   outcome or stale finding. If only a comment or reset was recorded, continue below
   for the missing step alone.
3. For an outstanding finding, check every prior destination by “Reconcile” in
   [Delivery](delivery.md) and each wake by [Dispatch](dispatch.md). If ownership, delivery
   or work in flight is uncertain, keep the finding pending and stop for that work.
4. The chief routes through the Project coordinator. The coordinator alone forwards to
   the current immediate officer when another officer owns recovery. A former owner stops.
   As immediate officer, continue at the ticket history check in
   `skills/roles/officers/coordinator/resources/recover-a-ticket.md` from the repository root,
   even after a restart before your first comment.
5. As sender, if the current destination already received the finding, follow its progress
   without resending. A former destination's receipt ends only that handoff. If a handoff
   is still needed, follow “Send” in [Delivery](delivery.md). Use a distinct pending reference
   for each new destination under the same finding. Recheck ownership just before sending.
   If it changed, reassess from step 1.
