# Liveness

## A liveness finding

Exits:

- A liveness finding on a ticket that is alive: comment `liveness <UTC time>: alive`, and the finding snoozes one window.
- A liveness finding on a ticket whose record is behind: comment `liveness <UTC time>: record behind` and bring the record up to date (Done, a blocker Bug, …).
- A liveness finding on a stopped ticket: comment `liveness <UTC time>: stopped`, set the ticket back to Todo, then resume the thread or dispatch a fresh agent; the old thread link stays as history.

## Save, resume and end

- Save each finding as its `liveness <UTC time>: <outcome>` comment and resume the ticket from its last posted SHA; end resolved once the ticket is alive, up to date or restarted, or escalated, when it needs him, through its coordinator's own envoy, never through you.
