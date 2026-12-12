# Liveness

## A liveness finding

Re-read the Linear ticket and apply “Holds” in `/wayfinder` on every resume and immediately
before passing the finding to the Project coordinator. If held at any step, skip the rest
of recovery and continue with other tickets.
Once every hold is validly released, reassess the finding against the current record.

The coordinator owns recovery by “3. Watch” in `/coordinator`. It re-reads the Linear ticket
for holds immediately before each comment, record update, status change, resume or replacement,
even between a stopped comment and the reset to Todo.

## Save, resume and end

- Use the coordinator's `liveness <UTC time>: <outcome>` comment as the record of the finding.
- Before each resume or replacement, the coordinator follows “One dispatcher” in `/wayfinder`
  and reuses existing work. A resume starts from the ticket's last posted SHA.
  If a replacement is needed, its captain's brief includes the hold instructions.
- End resolved once the ticket is alive, up to date or restarted. Escalate a call only he can
  make through the coordinator's own envoy.
