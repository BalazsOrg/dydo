---- MODULE Captain ----
\* A captain and its ticket: the model, the hand-written twin of the process the role skills
\* describe. Written by hand; no build step writes this file.
\*
\* This is the frame (DYD-1504), brought up to his rulings of 2026-12-02 on DYD-1621 (DYD-1657): no
\* hop types and no Fix or Merge ticket; a review's blockers are Bugs under the ticket it judged; each
\* round is a new Review ticket; a change is Done only when it is merged, and its own captain repairs
\* its merge; a sub-review hands back findings only. It holds the steps for each arrow of the chart he
\* approved (chart.mmd, DYD-1440), and the few steps inside a chart state that the arrows' conditions
\* need. Each action names the register rows it rests on (register.md, the register's entry page, says
\* which file holds them). The phase parts replace the actions of their section with the full process their register rows name: part 2 intake and
\* Questions, part 3 the split, part 4 review and merge. Until then the frame is the chart's level,
\* and no more.
\*
\* view-map.mjs shows each model state as one chart state, puts each action under one chart arrow or
\* inside one chart state, and gives each arrow the condition its words claim. check-chart.mjs runs
\* TLC on this file and tests those conditions on every step.
EXTENDS CaptainBase

\* ==== Part 2: intake and Questions ====

\* FR1, IQ1: the ticket is held by another agent or is closed, so it goes back untouched with the
\* reason. Nobody set it In Progress.
CannotTake ==
    /\ state = "Dispatched"
    /\ ticket \in {"held", "closed"}
    /\ state' = "HandedBack"
    /\ event' = {Ev("cannot take", "captain"), Ev("hand back", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* FR2, IQ2: the ticket is free, and whoever starts a step sets it In Progress; the ticket and its
\* brief say what its result is and, for a change, whether it goes to its own review and merge (the
\* writer hands it back mergeable and In Review; its officer opens its Review, a fresh reviewer judges
\* it, and on a PASS it lands by register RM14's route; W42) or is returned to be wired with the whole. Only a change is merged; an
\* answer's call is open.
Take ==
    /\ state = "Dispatched"
    /\ ticket = "free"
    /\ state' = "Taken"
    /\ event' = {Ev("set In Progress", "captain")}
    /\ kind' \in Kinds
    /\ merges' \in IF kind' = "change" THEN BOOLEAN ELSE {FALSE}
    /\ call' = IF kind' = "answer" THEN "open" ELSE "none"
    \* FR32, RM33: a Review ticket, whose result is a verdict or findings, carries one Scope label.
    /\ scope' \in IF kind' \in {"verdict", "findings"} THEN Scopes ELSE {"none"}
    /\ UNCHANGED <<ticket, proved, written, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* FR3, IQ6: the ticket fits one agent, about 100k tokens of context, so it does the work itself.
WorkItself ==
    /\ state = "Taken"
    /\ state' = "Leaf"
    /\ event' = {Ev("fits one agent", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* FR4, IQ6: the ticket needs more than one agent, so it splits it.
Split ==
    /\ state = "Taken"
    /\ state' = "Cutting"
    /\ event' = {Ev("needs more than one agent", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* FR5, IQ7: the escape hatch. The work proves too big, so it splits what is left: its result is not
\* in yet.
SplitTheRest ==
    /\ state = "Leaf"
    /\ asked = "none"
    /\ ~ResultIn
    /\ state' = "Cutting"
    /\ event' = {Ev("proves too big", "captain")}
    /\ proved' = FALSE
    /\ UNCHANGED <<ticket, scope, kind, merges, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* IQ8: the author proves its change with receipts. Nothing in it waits on an answer.
ProveTheWork ==
    /\ state = "Leaf"
    /\ kind = "change"
    /\ ~proved
    /\ asked = "none"
    /\ proved' = TRUE
    /\ event' = {Ev("prove the work", "captain")}
    /\ UNCHANGED <<ticket, scope, state, kind, merges, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* The captain's own result is written in the leaf, or once its parts are back and it has found its
\* contract met.
ResultReady == state = "Leaf" \/ (state = "Waiting" /\ part = "back" /\ contract = "met")

\* FR26, FR27, FR31: the root captain of a review decides its verdict, and FAIL has at least one
\* blocker. With a FAIL it files each blocker as a Bug under the ticket it judged.
WriteTheVerdict ==
    /\ kind = "verdict"
    /\ verdict = "none"
    /\ asked = "none"
    /\ ResultReady
    /\ \/ verdict' = "pass" /\ blockers' = {}
       \/ verdict' = "fail" /\ blockers' \in (SUBSET Blockers) \ {{}}
    /\ event' = {Ev("write the verdict", "captain")} \cup (IF verdict' = "fail" THEN {Ev("file the blocker Bugs", "captain")} ELSE {})
    /\ UNCHANGED <<ticket, scope, state, kind, merges, proved, written, call, asked, part, contract, gates, landed, ci>>

\* FR26, IQ14: a Question's captain settles its call.
AnswerTheCall ==
    /\ kind = "answer"
    /\ call = "open"
    /\ asked = "none"
    /\ ResultReady
    /\ call' = "settled"
    /\ event' = {Ev("answer the call", "captain")}
    /\ UNCHANGED <<ticket, scope, state, kind, merges, proved, written, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* FR24, FR31: a sub-review writes its findings, and hands back findings only; a Wayfinding captain
\* writes its cut.
WriteTheResult ==
    /\ kind \in {"findings", "cut"}
    /\ ~written
    /\ asked = "none"
    /\ ResultReady
    /\ written' = TRUE
    /\ event' = {Ev("write the result", "captain")}
    /\ UNCHANGED <<ticket, scope, state, kind, merges, proved, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* IQ9: the work meets a call outside the captain's job that is not obvious and reversible.
MeetACall ==
    /\ state = "Leaf"
    /\ asked = "none"
    /\ asked' = "needed"
    /\ event' = {Ev("meet a call it may not decide", "captain")}
    /\ UNCHANGED <<ticket, scope, state, kind, merges, proved, written, call, part, contract, verdict, blockers, gates, landed, ci>>

\* FR6, IQ9: a call it may not decide becomes a Question for a fresh agent: the captain passes the
\* need up, and the officer that receives it opens the Question. The frame folds the two into one step.
AskAQuestion ==
    /\ state = "Leaf"
    /\ asked = "needed"
    /\ state' = "Asking"
    /\ asked' = "open"
    /\ event' = {Ev("pass the need up", "captain"), Ev("open a Question", "officer")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, part, contract, verdict, blockers, gates, landed, ci>>

\* FR7, IQ11: the one way out of the wait, the answer on the Question.
Answered ==
    /\ state = "Asking"
    /\ asked = "open"
    /\ state' = "Leaf"
    /\ asked' = "none"
    /\ event' = {Ev("answer", "question")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, part, contract, verdict, blockers, gates, landed, ci>>

\* FR9, FR24, IQ25: the contract is met and nothing of it goes to a merge, so it closes the ticket. Its
\* result is not a change: a change is Done only when it is merged.
CloseLeaf ==
    /\ state = "Leaf"
    /\ ~merges
    /\ kind # "change"
    /\ asked = "none"
    /\ ResultIn
    /\ state' = "Done"
    /\ event' = {Ev("close", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* FR9, FR24, IQ25: a change wired with the whole, not on its own review and merge, is proved, so the
\* captain returns the change to its
\* officer for its merge and leaves the ticket open: a change is Done only once it is merged. Who sets
\* it Done then is not in his words (DYD-1660); this captain's run ends here.
ReturnTheWork ==
    /\ state = "Leaf"
    /\ kind = "change"
    /\ ~merges
    /\ asked = "none"
    /\ ResultIn
    /\ state' = "Returned"
    /\ event' = {Ev("return the change for its merge", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* FR10, IQ26: the work cannot be done inside this ticket, so it goes to its officer. Its result is
\* not in: a leaf whose result is in has done its work.
HandBackTheWork ==
    /\ state = "Leaf"
    /\ ~ResultIn
    /\ state' = "HandedBack"
    /\ event' = {Ev("cannot be done inside the ticket", "captain"), Ev("hand back", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* ==== Part 3: the split ====

\* FR11, SP2, SP3, FR34: each part is dispatched as a sub-ticket, carrying this ticket's Type; a
\* review's sub-reviews carry its Scope as well.
Dispatch ==
    /\ state = "Cutting"
    /\ state' = "Waiting"
    /\ part' = "out"
    /\ event' = {Ev("dispatch the parts", "captain"), Ev("give the parts this ticket's Type", "captain")}
                \cup (IF kind \in {"verdict", "findings"} THEN {Ev("give the parts this ticket's Scope", "captain")} ELSE {})
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, contract, verdict, blockers, gates, landed, ci>>

\* FR12, SP10: the work cannot be cut inside this ticket, so it goes to its officer.
HandBackTheCut ==
    /\ state = "Cutting"
    /\ state' = "HandedBack"
    /\ event' = {Ev("cannot be cut inside the ticket", "captain"), Ev("hand back", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* SP3, SP7: a part returns.
PartBack ==
    /\ state = "Waiting"
    /\ part = "out"
    /\ part' = "back"
    /\ event' = {Ev("a part returns", "part")}
    /\ UNCHANGED <<ticket, scope, state, kind, merges, proved, written, call, asked, contract, verdict, blockers, gates, landed, ci>>

\* SP7, SP8, SP10: a part is back, and the captain checks its contract against the spec: not met yet,
\* met, or it cannot be met inside this ticket.
CheckTheContract ==
    /\ state = "Waiting"
    /\ part = "back"
    /\ contract = "unchecked"
    /\ contract' \in {"not met", "met", "cannot be met"}
    /\ event' = {Ev("check the contract against the spec", "captain")}
    /\ UNCHANGED <<ticket, scope, state, kind, merges, proved, written, call, asked, part, verdict, blockers, gates, landed, ci>>

\* FR13, SP6, SP7: a part is back and the contract is not met yet, so it cuts the next parts.
CutTheNextParts ==
    /\ state = "Waiting"
    /\ part = "back"
    /\ contract = "not met"
    /\ state' = "Cutting"
    /\ part' = "none"
    /\ contract' = "unchecked"
    /\ event' = {Ev("cut the next parts", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, verdict, blockers, gates, landed, ci>>

\* FR14, SP10: a part shows the contract cannot be met inside this ticket, so it goes to its officer.
HandBackTheWhole ==
    /\ state = "Waiting"
    /\ part = "back"
    /\ contract = "cannot be met"
    /\ state' = "HandedBack"
    /\ event' = {Ev("a part shows the contract cannot be met", "captain"), Ev("hand back", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* SP16: the parts of a change merge into the parent, proved by their gates on the merge SHA: the
\* whole's receipts. The parent's own merge onward is a step of its own.
WireTheParts ==
    /\ state = "Waiting"
    /\ part = "back"
    /\ contract = "met"
    /\ kind = "change"
    /\ asked = "none"
    /\ part' = "wired"
    /\ proved' = TRUE
    /\ event' = {Ev("wire the parts", "captain")}
    /\ UNCHANGED <<ticket, scope, state, kind, merges, written, call, asked, contract, verdict, blockers, gates, landed, ci>>

\* FR15, SP17, RM1: the parts are back and wired into a change that goes to its own review and merge:
\* the captain hands it back mergeable and In Review, and its officer opens the Review and dispatches a
\* reviewer (W42).
SendTheWholeToReview ==
    /\ state = "Waiting"
    /\ part = "wired"
    /\ merges
    /\ proved
    /\ asked = "none"
    /\ state' = "InReview"
    /\ part' = "none"
    /\ verdict' = "due"
    /\ scope' \in Scopes
    /\ event' = {Ev("hand the mergeable change back In Review", "captain"), Ev("open a new Review ticket", "officer"), Ev("dispatch a reviewer", "officer")}
    /\ UNCHANGED <<ticket, kind, merges, proved, written, call, asked, contract, blockers, gates, landed, ci>>

\* FR16, FR24, SP18: the parts are back, the contract is met and nothing of it goes to a merge, so it
\* closes the ticket. Its result is in, and is not a change: a change is Done only when it is merged.
CloseTheWhole ==
    /\ state = "Waiting"
    /\ part = "back"
    /\ contract = "met"
    /\ ~merges
    /\ kind # "change"
    /\ asked = "none"
    /\ ResultIn
    /\ state' = "Done"
    /\ part' = "none"
    /\ event' = {Ev("close", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, contract, verdict, blockers, gates, landed, ci>>

\* FR16, FR24, SP16: a change whose parts are wired into it, proved, with its contract met, which is
\* itself wired with the whole above, not on its own review and merge: it is not merged yet, so it is returned to its officer for its merge,
\* the ticket left open, as a leaf's change is.
ReturnTheWhole ==
    /\ state = "Waiting"
    /\ part = "wired"
    /\ contract = "met"
    /\ ~merges
    /\ kind = "change"
    /\ proved
    /\ asked = "none"
    /\ state' = "Returned"
    /\ part' = "none"
    /\ event' = {Ev("return the change for its merge", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, contract, verdict, blockers, gates, landed, ci>>

\* ==== Part 4: review and merge ====

\* FR8, RM1, FR32, RM33: the change is whole and goes to its own review and merge, so after the author's
\* proof the captain hands it back mergeable and In Review (W42), and its officer opens the round's own Review ticket beside it, with one Scope label, and dispatches a
\* reviewer onto it.
SendLeafToReview ==
    /\ state = "Leaf"
    /\ merges
    /\ proved
    /\ asked = "none"
    /\ state' = "InReview"
    /\ verdict' = "due"
    /\ scope' \in Scopes
    /\ event' = {Ev("hand the mergeable change back In Review", "captain"), Ev("open a new Review ticket", "officer"), Ev("dispatch a reviewer", "officer")}
    /\ UNCHANGED <<ticket, kind, merges, proved, written, call, asked, part, contract, blockers, gates, landed, ci>>

\* FR26, FR27, FR31, RM3: the fresh reviewer, the root captain of the round's own Review ticket, writes
\* the verdict. FAIL has at least one blocker, and PASS none. With a FAIL it files each blocker as a
\* Bug under this ticket, labelled blocker.
TheReviewerWritesTheVerdict ==
    /\ state = "InReview"
    /\ verdict = "due"
    /\ \/ verdict' = "pass" /\ blockers' = {}
       \/ verdict' = "fail" /\ blockers' \in (SUBSET Blockers) \ {{}}
    /\ event' = {Ev("write the verdict", "reviewer")} \cup (IF verdict' = "fail" THEN {Ev("file the blocker Bugs", "reviewer")} ELSE {})
    /\ UNCHANGED <<ticket, scope, state, kind, merges, proved, written, call, asked, part, contract, gates, landed, ci>>

\* FR18: the verdict is PASS, so the merge comes next.
Pass ==
    /\ state = "InReview"
    /\ verdict = "pass"
    /\ state' = "Merging"
    /\ verdict' = "none"
    /\ event' = {Ev("act on PASS", "officer")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, part, contract, blockers, gates, landed, ci>>

\* FR17, RM6, RM8: the verdict is FAIL and no blocker is fundamental. Its blockers are Bugs under
\* this ticket, and the ticket goes back to In Progress while they are fixed; no Fix ticket exists.
\* Fixing them moves the head, so its proof is owed.
Fail ==
    /\ state = "InReview"
    /\ verdict = "fail"
    /\ "fundamental" \notin blockers
    /\ state' = "Fixing"
    /\ verdict' = "none"
    /\ proved' = FALSE
    /\ event' = {Ev("act on FAIL", "captain"), Ev("set In Progress", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, written, call, asked, part, contract, blockers, gates, landed, ci>>

\* FR19, FR33, RM6, RM12: a blocker is fundamental or a new requirement, so it cannot be fixed inside
\* this ticket. Like every FAIL, it sets the ticket back to In Progress; then it goes to its officer to
\* re-plan.
Replan ==
    /\ state = "InReview"
    /\ verdict = "fail"
    /\ "fundamental" \in blockers
    /\ state' = "HandedBack"
    /\ verdict' = "none"
    /\ event' = {Ev("act on FAIL", "captain"), Ev("set In Progress", "captain"), Ev("hand back", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, part, contract, blockers, gates, landed, ci>>

\* RM9: the holder of the blocker Bugs sets each In Progress, fixes it and closes it Done, and the
\* fixed head is proved.
FixTheBugs ==
    /\ state = "Fixing"
    /\ blockers # {}
    /\ ~proved
    /\ proved' = TRUE
    /\ event' = {Ev("fix the blocker Bugs", "bug")}
    /\ UNCHANGED <<ticket, scope, state, kind, merges, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* RM15, RM16: the change's own captain resolves the CONFLICT, or fixes the real red, on its branch,
\* and proves the repaired head.
ProveTheRepair ==
    /\ state = "Fixing"
    /\ blockers = {}
    /\ part = "none"
    /\ ~proved
    /\ proved' = TRUE
    /\ event' = {Ev("prove the repair", "captain")}
    /\ UNCHANGED <<ticket, scope, state, kind, merges, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* RM16, FR34: a CONFLICT too big for the change's own captain is cut as a sub-ticket of the change,
\* carrying its parent's Type. A real red is not a conflict, and is never cut this way.
CutTheConflict ==
    /\ state = "Fixing"
    /\ blockers = {}
    /\ gates = "conflict"
    /\ part = "none"
    /\ ~proved
    /\ part' = "out"
    /\ event' = {Ev("cut the conflict as a sub-ticket", "captain"), Ev("give the parts this ticket's Type", "captain")}
    /\ UNCHANGED <<ticket, scope, state, kind, merges, proved, written, call, asked, contract, verdict, blockers, gates, landed, ci>>

\* FR21, RM26: the conflict's sub-ticket comes back unresolved, so the repair cannot be done inside this
\* ticket, and it goes to its officer.
TheConflictComesBackUndone ==
    /\ state = "Fixing"
    /\ part = "out"
    /\ state' = "HandedBack"
    /\ event' = {Ev("the conflict sub-ticket comes back undone", "part"), Ev("hand back", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* RM16: the conflict's sub-ticket returns with the resolution, merged into the change's branch and
\* proved there.
TheConflictIsBack ==
    /\ state = "Fixing"
    /\ part = "out"
    /\ part' = "none"
    /\ proved' = TRUE
    /\ event' = {Ev("a part returns", "part")}
    /\ UNCHANGED <<ticket, scope, state, kind, merges, written, call, asked, contract, verdict, blockers, gates, landed, ci>>

\* FR20, RM4, RM9, RM16, FR32: the blocker Bugs are Done, or the repair is, so the captain hands the change back
\* mergeable and In Review, and its officer opens a new
\* Review ticket and a fresh reviewer looks again. After the blocker Bugs, the round keeps the Scope of
\* the round it follows; after a repair of the merge the officer judges the merge's size on record: a
\* small one gets a Leaf evidence check, a big one a Ticket review. The repaired merge's red or
\* CONFLICT is cleared with the new round.
ReviewAgain ==
    /\ state = "Fixing"
    /\ proved
    /\ asked = "none"
    /\ state' = "InReview"
    /\ verdict' = "due"
    /\ blockers' = {}
    /\ gates' = "none"
    /\ scope' \in IF blockers # {} THEN {scope} ELSE {"leaf", "ticket"}
    /\ event' = {Ev("hand the mergeable change back In Review", "captain"), Ev("open a new Review ticket", "officer"), Ev("dispatch a reviewer", "officer")}
                \cup (IF blockers # {} THEN {} ELSE IF scope' = "leaf" THEN {Ev("judge the merge small", "officer")} ELSE {Ev("judge the merge big", "officer")})
    /\ UNCHANGED <<ticket, kind, merges, proved, written, call, asked, part, contract, landed, ci>>

\* FR21, RM26: a blocker Bug comes back undone, the head not proved, and this captain passes it on.
HandBackTheBugs ==
    /\ state = "Fixing"
    /\ blockers # {}
    /\ ~proved
    /\ state' = "HandedBack"
    /\ event' = {Ev("a blocker Bug comes back undone", "bug"), Ev("hand back", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* FR21, RM26: the repair of the merge cannot be done inside this ticket, so it goes to its officer.
HandBackTheRepair ==
    /\ state = "Fixing"
    /\ blockers = {}
    /\ part = "none"
    /\ ~proved
    /\ state' = "HandedBack"
    /\ event' = {Ev("the repair cannot be done inside the ticket", "captain"), Ev("hand back", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* RM14, RM15: the gates run on the combined tree: a green receipt, a real red, or a CONFLICT.
RunTheGates ==
    /\ state = "Merging"
    /\ landed = "no"
    /\ gates = "none"
    /\ gates' \in {"green", "red", "conflict"}
    /\ event' = {Ev("run the gates", "tools")}
    /\ UNCHANGED <<ticket, scope, state, kind, merges, proved, written, call, asked, part, contract, verdict, blockers, landed, ci>>

\* RM14, RM20: the gates are green, so the captain's officer lands the change (W42), by `dydo merge`
\* into its `feature/*` branch. The frame models that merge only; a merge into master, by RM21 to
\* RM25, is owed by part 4.
Land ==
    /\ state = "Merging"
    /\ landed = "no"
    /\ gates = "green"
    /\ landed' = "in"
    /\ gates' = "none"
    /\ event' = {Ev("merge", "officer")}
    /\ UNCHANGED <<ticket, scope, state, kind, merges, proved, written, call, asked, part, contract, verdict, blockers, ci>>

\* FR22, FR24, RM17: the merge is in and its gates and CI are green on the merge SHA, so it closes the
\* ticket.
GreenOnTheMergeSha ==
    /\ state = "Merging"
    /\ landed = "in"
    /\ state' = "Done"
    /\ gates' = "green"
    /\ ci' = "green"
    /\ event' = {Ev("green on the merge SHA", "tools"), Ev("watch CI on the merge", "officer"), Ev("close", "captain")}
    /\ UNCHANGED <<ticket, scope, kind, merges, proved, written, call, asked, part, contract, verdict, blockers, landed>>

\* FR23, RM15: the merge is not clean and green: a CONFLICT or a real red gate is on record before the
\* merge. The change's own captain takes it back to repair it on its branch; no Fix ticket exists. The
\* repair moves the head, so its proof is owed. The red or the CONFLICT stays on record through the
\* repair, until the round on the repaired head.
Repair ==
    /\ state = "Merging"
    /\ landed = "no"
    /\ gates \in {"red", "conflict"}
    /\ state' = "Fixing"
    /\ proved' = FALSE
    /\ event' = {Ev("send the merge back to the writer", "officer")}
    /\ UNCHANGED <<ticket, scope, kind, merges, written, call, asked, part, contract, verdict, blockers, gates, landed, ci>>

\* An end has no step out (FR25); this keeps the deadlock check for every other state.
Ended == state \in Ends /\ UNCHANGED vars

Next ==
    \/ CannotTake
    \/ Take
    \/ WorkItself
    \/ Split
    \/ SplitTheRest
    \/ ProveTheWork
    \/ WriteTheVerdict
    \/ AnswerTheCall
    \/ WriteTheResult
    \/ MeetACall
    \/ AskAQuestion
    \/ Answered
    \/ CloseLeaf
    \/ ReturnTheWork
    \/ HandBackTheWork
    \/ Dispatch
    \/ HandBackTheCut
    \/ PartBack
    \/ CheckTheContract
    \/ CutTheNextParts
    \/ HandBackTheWhole
    \/ WireTheParts
    \/ SendTheWholeToReview
    \/ CloseTheWhole
    \/ ReturnTheWhole
    \/ SendLeafToReview
    \/ TheReviewerWritesTheVerdict
    \/ Pass
    \/ Fail
    \/ Replan
    \/ FixTheBugs
    \/ ProveTheRepair
    \/ CutTheConflict
    \/ TheConflictIsBack
    \/ TheConflictComesBackUndone
    \/ ReviewAgain
    \/ HandBackTheBugs
    \/ HandBackTheRepair
    \/ RunTheGates
    \/ Land
    \/ GreenOnTheMergeSha
    \/ Repair
    \/ Ended

Spec == Init /\ [][Next]_vars
====
