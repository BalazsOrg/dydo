---- MODULE CaptainProperties ----
EXTENDS Captain

\* Hand-written from the register's rows (statechart/captain/register.md), never from the model: a
\* property says what its row requires, and when the model breaks one, the model is wrong. Each
\* property names its row. These are the frame's properties (part 1, DYD-1504); the parts that build
\* the phases add the properties their rows name.
\*
\* A property reads an event from the event record, `event`: the set of events the step is, each
\* with its name and who takes it. It never infers an event from the state a step lands in.
\*
\* seen is passive: the states this captain has been in. Every model step has exactly one observer
\* extension, no step is disabled and no fairness is added. run.py replaces PropertyInit and
\* PropertyNext for its deliberate wrong step.
VARIABLE seen
PropertyInit == Init /\ seen = {state}
PropertyNext == Next /\ seen' = seen \cup {state'}

\* The step being checked has an event named n.
Happens(n) == \E x \in event' : x.name = n
\* The step has an event named n, and every event of that name in it is taken by actor a.
OnlyBy(n, a) == Happens(n) /\ \A x \in event' : x.name = n => x.by = a
\* The step before it ended the captain's run: a close, a change returned for its merge, or a hand-back.
EndedBefore == \E x \in event : x.name \in {"close", "return the change for its merge", "hand back"}

\* FR24 (core "A ticket", K34; DYD-1621 W38): "it is done when its contract is met", and a change is
\* Done only when it is merged. A close comes only from the captain, with nothing waiting on an
\* answer, and with the contract met: a change on its own review and merge has its merge in, run by its
\* officer, with its gates and CI green on the merge SHA and the officer's CI watch (R20, W42); a change
\* wired with the whole never closes under its captain: once proved (a
\* leaf's change, or its parts wired into it with its contract met) it is returned for its merge and
\* the ticket stays open; any other ticket has its result in (a verdict written; an answer's call
\* settled; findings or a cut written).
FR24_DoneWhenTheContractIsMet ==
    [][ /\ Happens("close") =>
            /\ OnlyBy("close", "captain")
            /\ asked = "none"
            /\ IF merges
               THEN landed' = "in" /\ gates' = "green" /\ ci' = "green" /\ OnlyBy("watch CI on the merge", "officer")
               ELSE CASE kind = "change" -> FALSE
                      [] kind = "verdict" -> verdict \in {"pass", "fail"}
                      [] kind = "answer" -> call = "settled"
                      [] OTHER -> written
        /\ Happens("return the change for its merge") =>
            /\ kind = "change" /\ ~merges /\ proved /\ asked = "none" /\ ~Happens("close")
            /\ state = "Waiting" => contract = "met" /\ part = "wired"
    ]_<<vars, seen>>

\* FR25 (AGENTS.md "Sort yourself", H1): an officer holds its ticket to the end and returns; what goes up goes to the
\* officer above. After a close or a hand-back nothing more happens.
FR25_EndsAreFinal ==
    [][EndedBefore => UNCHANGED vars]_<<vars, seen>>

\* FR26 (core "Who decides what", R33, K29): an agent decides what its ticket makes its job to
\* decide, and never judges its own work. A verdict on a change is written by the fresh reviewer on
\* the round's own Review ticket alone, never by the captain or a blocker Bug's holder; a ticket whose result is a
\* verdict writes its own; a Question's captain alone settles its own call, and only for an answer.
FR26_EachDecidesItsJob ==
    [][ /\ Happens("write the verdict") =>
            IF kind = "verdict" THEN OnlyBy("write the verdict", "captain")
            ELSE kind = "change" /\ OnlyBy("write the verdict", "reviewer")
        /\ Happens("answer the call") => kind = "answer" /\ OnlyBy("answer the call", "captain")
    ]_<<vars, seen>>

\* FR27 (core "Review severities", R11): FAIL means at least one blocker, and PASS means none.
FR27_FailHasABlocker ==
    [][Happens("write the verdict") =>
        \/ verdict' = "fail" /\ blockers' # {}
        \/ verdict' = "pass" /\ blockers' = {}
    ]_<<vars, seen>>

\* FR28 (core "Review severities", R34): "A verdict is not reviewed again." A reviewer is dispatched
\* only onto a change; never onto a verdict, a seat's findings, an answer or a cut.
FR28_AVerdictIsNotReviewedAgain ==
    [][Happens("dispatch a reviewer") => kind = "change"]_<<vars, seen>>

\* The position each event belongs to, from the register's rows: the officer dispatches the captain and
\* opens a Question (IQ9), and, for a change on its own review and merge, opens each Review ticket,
\* dispatches its reviewer, judges a repaired merge's size, acts on a PASS, merges, watches CI and sends
\* an unclean merge back to the writer (W42, RM1, RM15, FR32); the Question's captain answers (IQ11), a part's holder returns it (SP3), the holder
\* of the blocker Bugs fixes them or hands one back undone (RM9, RM26), the tools run the gates (RM15,
\* RM17), the reviewer writes the verdict on a change and files its Bugs, and any other ticket's captain
\* its own (FR26, FR31), and the captain, the writer, takes every other step of its ticket: its hand-back In Review, its
\* action on a FAIL and its own repair included.
Owner(n) ==
    CASE n \in {"dispatched", "open a Question", "open a new Review ticket", "dispatch a reviewer", "act on PASS",
                "merge", "send the merge back to the writer", "judge the merge small", "judge the merge big",
                "watch CI on the merge"} -> "officer"
      [] n = "answer" -> "question"
      [] n \in {"a part returns", "the conflict sub-ticket comes back undone"} -> "part"
      [] n \in {"fix the blocker Bugs", "a blocker Bug comes back undone"} -> "bug"
      [] n \in {"run the gates", "green on the merge SHA"} -> "tools"
      [] n \in {"write the verdict", "file the blocker Bugs"} -> IF kind = "change" THEN "reviewer" ELSE "captain"
      [] OTHER -> "captain"

\* A fact changed in the step, and one of the events named in s is in it.
By(s) == \E x \in event' : x.name \in s

\* FR29 (the event record, DYD-1504 contract 3; W1): the record is faithful. Every event of a step is
\* taken by the position it belongs to, and by no other. Each fact a rule decides on changes only in a
\* step whose events name that change, so a property that reads the events sees every such change.
FR29_TheRecordIsFaithful ==
    [][ /\ \A x \in event' : x.by = Owner(x.name)
        /\ ticket' = ticket
        /\ (state' = "Done" /\ state # "Done") => By({"close"})
        /\ scope' # scope => (By({"open a new Review ticket"}) \/ (state = "Dispatched" /\ By({"set In Progress"})))
        /\ (kind' # kind \/ merges' # merges) => By({"set In Progress"})
        /\ (proved' /\ ~proved) => By({"prove the work", "fix the blocker Bugs", "prove the repair", "a part returns", "wire the parts"})
        /\ (proved /\ ~proved') => By({"act on FAIL", "send the merge back to the writer", "proves too big"})
        /\ written' # written => By({"write the result"})
        /\ (call' # call) => By(IF call' = "open" THEN {"set In Progress"} ELSE {"answer the call"})
        /\ (asked' # asked) =>
             By(CASE asked' = "needed" -> {"meet a call it may not decide"}
                  [] asked' = "open" -> {"open a Question"}
                  [] OTHER -> {"answer"})
        /\ (part' # part) =>
             By(CASE part' = "out" -> {"dispatch the parts", "cut the conflict as a sub-ticket"}
                  [] part' = "back" -> {"a part returns"}
                  [] part' = "wired" -> {"wire the parts"}
                  [] OTHER -> {"cut the next parts", "dispatch a reviewer", "close", "a part returns", "return the change for its merge"})
        /\ (contract' # contract) =>
             By(IF contract' = "unchecked" THEN {"cut the next parts"} ELSE {"check the contract against the spec"})
        /\ (verdict' # verdict) =>
             By(CASE verdict' = "due" -> {"dispatch a reviewer"}
                  [] verdict' \in {"pass", "fail"} -> {"write the verdict"}
                  [] OTHER -> {"act on PASS", "act on FAIL"})
        /\ blockers' # blockers =>
             By(IF blockers' = {} THEN {"write the verdict", "dispatch a reviewer"} ELSE {"write the verdict"})
        /\ (gates' # gates) =>
             By(IF gates' = "none" THEN {"merge", "dispatch a reviewer"} ELSE {"run the gates", "green on the merge SHA"})
        /\ landed' # landed => By({"merge"})
        /\ ci' # ci => By({"green on the merge SHA"})
    ]_<<vars, seen>>

\* FR31 (DYD-1621 W35, W36): a sub-review hands back findings only. Only a review's root captain, the
\* writer of its verdict, files the blocker Bugs, and it files them with every FAIL it writes: each
\* blocker of a FAIL is a Bug under the ticket judged, filed in the step that writes that FAIL, and
\* never by a ticket whose result is findings. Should Bugs are RM29's, owed.
FR31_OnlyTheRootFilesTheBugs ==
    [][ /\ Happens("file the blocker Bugs") =>
            /\ kind \in {"change", "verdict"}
            /\ Happens("write the verdict")
            /\ verdict' = "fail"
        /\ (Happens("write the verdict") /\ verdict' = "fail") => Happens("file the blocker Bugs")
    ]_<<vars, seen>>

\* FR32 (DYD-1621 W36, W39): a Review ticket is never reopened; each round is a new Review ticket with
\* one Scope label. A reviewer is dispatched only onto a Review ticket opened in the same step, and
\* only when no round is open: the last verdict, if any, has been acted on. A round after the blocker
\* Bugs keeps the Scope of the round it follows; a round on a repaired merge is a Leaf evidence check,
\* or a Ticket review when the merge is big (W34, W38).
FR32_EachRoundIsANewReviewTicket ==
    [][ /\ Happens("dispatch a reviewer") =>
            /\ Happens("open a new Review ticket")
            /\ verdict = "none"
            /\ scope' \in Scopes
            /\ (state = "Fixing" /\ blockers # {}) => scope' = scope
            /\ (state = "Fixing" /\ blockers = {}) =>
                 /\ scope' \in {"leaf", "ticket"}
                 /\ scope' = "leaf" <=> Happens("judge the merge small")
                 /\ scope' = "ticket" <=> Happens("judge the merge big")
        /\ Happens("open a new Review ticket") => Happens("dispatch a reviewer")
        /\ Happens("dispatch a reviewer") => OnlyBy("hand the mergeable change back In Review", "captain")
        /\ (kind' \in {"verdict", "findings"}) => scope' \in Scopes
    ]_<<vars, seen>>

\* FR34 (DYD-1621 W37, W38): a part carries its parent's Type. Every sub-ticket this captain cuts, its
\* parts and a conflict too big for it, is given this ticket's Type in the step that cuts it.
\* A review's sub-reviews carry its Scope too (SP2, W39): a Review ticket that dispatches parts gives
\* them its one Scope in that step.
FR34_APartCarriesItsParentsType ==
    [][ /\ (Happens("dispatch the parts") \/ Happens("cut the conflict as a sub-ticket"))
            <=> Happens("give the parts this ticket's Type")
        /\ Happens("give the parts this ticket's Scope")
            <=> (Happens("dispatch the parts") /\ kind \in {"verdict", "findings"})
        /\ Happens("give the parts this ticket's Scope") => scope \in Scopes
    ]_<<vars, seen>>

\* FR35 (DYD-1621 W38): only a CONFLICT too big for the change's own captain is cut as a sub-ticket; a
\* real red gate is the writer's to repair.
FR35_OnlyAConflictIsCut ==
    [][Happens("cut the conflict as a sub-ticket") => gates = "conflict"]_<<vars, seen>>

\* FR33 (DYD-1621 W36): on every FAIL, the ticket it judged goes back to In Progress, whether its
\* blocker Bugs are fixed inside it or it goes back to its officer to re-plan.
FR33_AFailReopensTheWork ==
    [][Happens("act on FAIL") => OnlyBy("set In Progress", "captain")]_<<vars, seen>>
====
