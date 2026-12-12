# Question stages

Apply “Holds”, “Who decides” and “One dispatcher” in `/wayfinder` before each action.
At level 0, open no tickets and dispatch no subcaptains. Use Ask in `/ticket-captain`.
Council chairs go to “As council chair”.

## Before Wait or Ask

As officer, on receipt, restart, wake and release trace each need from its research
through linked Questions and wrappers, even after closure or reparenting. For a settled
answer (including a FAIL), user decision or confirmed withdrawal, [finish the Question](finish-question.md).
Stop there for that result. For other council returns follow [Council returns](council-return.md).

## Research

1. Reuse answers and active work. For a new need the authorised officer opens a
   `research` Question (AFK) and sends a fresh `/ticket-captain` with its Research resource.
2. As researcher, record a settled answer with reasons, sources and any FAIL with its blockers. Set it Done.
   On confirmed withdrawal record why and set it Canceled. Return either result
   to your officer by [Delivery](delivery.md) for “Before Wait or Ask” and stop.
3. Otherwise keep it open. Record the need, stage, sources, options, recommendation
   and waiting work. Choose `council` to decide or prepare, or `his-call` only if
   “Who decides” leaves it to the user.
4. At level 0 send the key and record by Ask, including Research's prepared handback
   for a user call. Leave the child to your officer. Above level 0 continue within scope.

## Continue the call

1. As the officer receiving a researched handoff or the researcher with authority,
   check “Before Wait or Ask”. Reuse a matching child by need and stage, even
   after a delay or reparenting. Open only a missing child under the research Question.
   Link the research and [waiting work](waiting-work.md) at creation. Return the key to the asker.
2. For `council` (AFK), the authorised dispatcher reuses any existing council
   or sends a fresh `/ticket-captain` to chair `/council` within the allowed depth.
3. For `his-call` (HITL), pass the existing key up to the Project coordinator's
   “HITL queue” in `/wayfinder`. Only the coordinator dispatches its envoy.

## As council chair

Use [Chair a council](chair.md) for seats, handback and result.
