# Question stages

Apply “Holds”, “Who decides” and “One dispatcher” in `/wayfinder` before each action.
At level 0, open no tickets and dispatch no subcaptains. Use Ask in `/ticket-captain`.
Council chairs go to “As council chair”.

## Before Wait or Ask

Trace even closed or reparented Questions and wrappers. Apply [Question returns](question-return.md)
as asker or officer, even without a reply. Stop for a pending FAIL.
As officer, follow [A level-0 Question](officer-answer.md) for a level-0 Ask. Otherwise
[finish answers and confirmed withdrawals](finish-question.md). Route other [council returns](council-return.md).

## Research

1. Reuse answers and assignments. For missing research the authorised officer opens
   or reuses the AFK `research` Question and sends a fresh `/ticket-captain` with Research.
2. As researcher, [trace any Review](review-evidence.md) before consultation and on return. Stop if pending.
   Record a settled answer, reasons, sources and any verified FAIL evidence. Set it Done.
   On confirmed withdrawal record why and set it Canceled. Return either result
   to your officer by [Delivery](delivery.md) for “Before Wait or Ask” and stop.
3. Otherwise keep it open. Record the need, stage, sources, options, recommendation
   and waiting work. Choose `council` to decide or prepare, or `his-call` only if
   “Who decides” leaves it to the user.
4. At level 0 send the key and record by Ask, including Research's prepared handback
   for a user call. Leave the child to your officer. Above level 0 continue within scope.

## Continue the call

1. As authorised researcher or receiving officer, [finish any resolution](finish-question.md) and stop.
   Otherwise reuse children by need and stage, even after delay or reparenting. Open only a missing
   child under research. Link [waiting work](waiting-work.md) and research. Return the key by [Delivery](delivery.md).
2. For `council` (AFK), the authorised dispatcher reuses any existing council
   or sends a fresh `/ticket-captain` to chair `/council` within the allowed depth.
3. For `his-call` (HITL), pass the existing key up to the Project coordinator's
   “HITL queue” in `/wayfinder`. Only the coordinator dispatches its envoy.

## As council chair

Use [Chair a council](chair.md) for seats, handback and result.
