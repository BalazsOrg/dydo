# Question stages

Apply “Holds”, “Who decides” and “One dispatcher” in `/wayfinder` before each action.
At level 0, dispatch no subcaptains. Pass Questions to your officer by Ask in `/ticket-captain`.
Recover an existing council by “As council chair”. Never dispatch a separate chair.

## Before Wait or Ask

Trace even closed or reparented Questions and wrappers. Apply [Question returns](question-return.md)
as asker or officer, even without a reply. Stop for a pending FAIL.
As officer, follow [A level-0 Question](officer-answer.md) for a level-0 Ask. Otherwise
[finish answers and confirmed withdrawals](finish-question.md). Route other [council returns](council-return.md).

## Research

1. Reuse answers and assignments. For missing research the authorised officer opens
   or reuses the AFK `research` Question and sends a fresh `/ticket-captain` with `/research`
   by Brief in `skills/roles/officers/ticket-captain/resources/brief.md` from the repository root.
2. As researcher, [trace any Review](review-evidence.md) before consultation and on return. Stop if pending.
   Record a settled answer, reasons, sources and any verified FAIL evidence. Set it Done.
   On confirmed withdrawal record why and set it Canceled. Return either result
   to your officer by [Delivery](delivery.md) for “Before Wait or Ask” and stop.
3. Keep research open. Record the need, sources, options, recommendation and waiting work.
   For a doubtful call or competing choices follow “As council chair” on your own ticket.
4. For a user call link your assignment to the `his-call` request. At level 0 use Ask and [Delivery](delivery.md) to send
   your officer the request reference, research key and record, including any prepared handback.
   Leave the child to your officer. Above level 0 continue within scope.

## Continue the call

1. As authorised researcher or receiving officer, apply [Question returns](question-return.md)
   including key recovery. Check [muster and volunteered answers](volunteered-answer.md). Stop on pending evidence.
   [Finish any resolution](finish-question.md) and stop.
2. Check [council readiness](council-readiness.md). Defer missing preparation to the convening
   captain. Only for an eligible user decision [open or reuse the `his-call` child](child-keys.md).
3. Recheck readiness before [Delivery](delivery.md). Pass only its key to the Project
   coordinator's “HITL queue”. Only the coordinator dispatches its envoy.

## As council chair

Use [Chair a council](chair.md) for seats, handback and result.
