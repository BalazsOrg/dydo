# Liveness

## A liveness finding

Your overnight check is a double check. Apply “Holds” in `/wayfinder` on every resume and
immediately before passing a finding to the Project coordinator. Skip held work and keep
checking other tickets. After release, reassess the finding against the current record.

Deliver the finding to the coordinator by “One dispatcher” in `/wayfinder`, including the
pending reference and receipt for this handoff. The coordinator routes it by “3. Watch”
in `/coordinator`. Only the officer immediately above the work records the outcome and
recovers the ticket.

## Save, resume and end

- On startup, every wake and each tick, check incoming findings and pending handoffs by
  “One dispatcher” in `/wayfinder`, even if the survey is clear. A receipt at the coordinator
  leaves the next step with it. Check the immediate officer's `liveness <UTC time>: <outcome>`
  comment and subsequent progress. A reset to Todo alone leaves recovery unfinished.
- End resolved once the ticket is alive, up to date or restarted. Escalate a call only he can
  make through the coordinator's own envoy.
