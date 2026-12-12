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
   and waiting work. Choose `council` to decide or prepare, or `his-call` only for a user decision.
4. Link your assignment to the request. At level 0 use Ask and [Delivery](delivery.md) to send
   your officer the request reference, research key and record, including any prepared handback.
   Leave the child to your officer. Above level 0 continue within scope.

## Continue the call

1. As authorised researcher or receiving officer, apply [Question returns](question-return.md)
   including key recovery. Check for [volunteered answers](volunteered-answer.md). Stop on pending evidence.
   [Finish any resolution](finish-question.md) and stop. Otherwise [open or reuse the requested stage](child-keys.md).
2. For `council` (AFK), the authorised dispatcher reuses any existing council
   or sends a fresh `/ticket-captain` to chair `/council` within the allowed depth.
3. For `his-call` check [council readiness](council-readiness.md) before [Delivery](delivery.md).
   Pass only the eligible child key to the coordinator's “HITL queue”. Only they dispatch its envoy.

## As council chair

Use [Chair a council](chair.md) for seats, handback and result.
