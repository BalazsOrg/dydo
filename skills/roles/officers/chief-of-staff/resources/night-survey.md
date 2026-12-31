# Night survey

- Each watch tick, read `dydo survey board <project>` for each open Project and compare it with your last observation; keep no shadow board.
- Before calling the tick quiet, check pending wakes and incoming and outgoing findings by “One dispatcher” in `/wayfinder`, even after restart with an empty survey. Follow [Liveness](liveness.md) for unresolved `liveness` findings. Pass other survey findings to the coordinator by “3. Watch” in `/coordinator`.
- Where progress is unclear, read the coordinator's thread, and a captain's only as needed, and check every nudge still unanswered.
- Look for an idle officer with runnable work, an unanswered nudge, a blocker that needs intervention and colliding work; an unchanged board or a quiet running task alone is no stall.
- A tick ends quiet only once every Project and every outstanding nudge is checked; a source you could not read leaves it incomplete, to resolve, never quiet.
