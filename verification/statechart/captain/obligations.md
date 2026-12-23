---
area: reference
type: reference
explains: ["verification/statechart/captain/**"]
---

# Captain chart obligations

Hand-written from the rows of the captain's rule register ([statechart/captain/register.md](../../../statechart/captain/register.md)), never from the model (K3). The register is the closed list of rules drawn from his recorded words, the spec and the core page; each property here is named after its row and says what that row requires. When the model breaks one, the model is wrong.

The model they judge is the frame of the captain model (DYD-1504), brought up to his DYD-1621 rulings at DYD-1657: `CaptainBase.tla` and `Captain.tla` in [statechart/captain/](../../../statechart/captain/README.md), at the chart's level, 12 states and 42 actions. The parts that build the phases (intake and Questions, the split, review and merge) add the properties their rows name, here, and register them in `CaptainProperties.cfg`.

## How a property reads the model

Every step of the model sets `event`, the event record: the set of events the step is, each with its name and who takes it. A property reads an event from it (`Happens`, and `OnlyBy` when the event is one position's alone) and never infers one from the state a step lands in. The facts a rule decides on are the model's other variables, and FR29 ties each change of a fact to the event that names it.

`seen` is the passive set of the states this captain has been in. Every model step has exactly one observer extension, no step is disabled, the model needs no bound, and no fairness is added.

## Properties

`CaptainProperties.cfg` registers eleven properties; the property run also checks `TypeOK`, from `Captain.cfg`, and the deadlock check.

| Property | Row | What it checks |
|---|---|---|
| FR24_DoneWhenTheContractIsMet | FR24 | A close is the captain's alone, with nothing waiting on an answer and the contract met: for a change that goes to its own review and merge, the merge in (run by its officer), with gates and CI green on the merge SHA and the officer's CI watch on record; any other change never closes under its captain (a change is Done only when it is merged), and is returned for its merge only proved, unclosed, with nothing waiting, and from its parts only once they are wired and its contract met; any other ticket's result in (a verdict written; an answer settled; findings or a cut written). |
| FR34_APartCarriesItsParentsType | FR34 | Every step that dispatches parts or cuts a conflict as a sub-ticket gives them this ticket's Type, and no other step does; a Review ticket that dispatches sub-reviews also gives them its one Scope, and no other step does. |
| FR35_OnlyAConflictIsCut | FR35 | A conflict is cut as a sub-ticket only when the gates on record show a CONFLICT, never for a real red. |
| FR25_EndsAreFinal | FR25 | After a step that closes the ticket, returns a change for its merge, or hands it back, nothing changes. |
| FR26_EachDecidesItsJob | FR26 | The verdict on a change is written by the reviewer alone, never the captain or a blocker Bug's holder; a verdict ticket's captain writes its own; only an answer's captain settles its call. |
| FR27_FailHasABlocker | FR27 | A verdict written FAIL has at least one blocker, and one written PASS has none. |
| FR28_AVerdictIsNotReviewedAgain | FR28 | A reviewer is dispatched only onto a change. |
| FR29_TheRecordIsFaithful | FR29 | Every event of a step is taken by the position it belongs to (`Owner`, from the register's rows), and by no other. The ticket as found never changes, and every other fact changes only in a step whose events name that change, each way it can change: the kind with the step that sets the ticket In Progress, a written verdict with its writing, the proof with a proof, a fix of the blocker Bugs, a repair or the wiring, its loss with a FAIL, a repair or a split, and so on for each variable. |
| FR31_OnlyTheRootFilesTheBugs | FR31 | The blocker Bugs are filed in every step that writes a FAIL and in no other, on a change or a verdict ticket, never by a ticket whose result is findings: a sub-review hands back findings only. |
| FR32_EachRoundIsANewReviewTicket | FR32 | Every dispatch of a reviewer, by the officer, comes with the writer handing the change back mergeable and In Review and opens a new Review ticket in the same step, with one Scope, only when no verdict is open; a ticket taken as a Review has one Scope from the take; a round after the blocker Bugs keeps the Scope, and a round on a repaired merge is a Leaf evidence check exactly when the officer judges the merge small, and a Ticket review exactly when it judges it big. FR29 lets the Scope change only on the take or with a new Review ticket. |
| FR33_AFailReopensTheWork | FR33 | Every step that acts on a FAIL sets the ticket back to In Progress, the re-plan included. |

The register's other property rows are owed by parts 2 to 4. The properties written for the model before the re-cut, at `9c67651e`, are there for those parts to draw on; each must be rewritten from its register row, reading the event record.

## What the model cannot show

- Who the agents are: the event record names the position that takes a step (the captain, its officer, a part's holder, the reviewer, root captain of the round's own Review ticket, the holder of the blocker Bugs, the Question's captain, Balazs, the tools), not which agent holds it. FR26 checks the positions; that the reviewer is not the same agent as the author is checked by reading the record.
- What a brief or a skill says. `statechart/captain/positions.md` is checked by reading.
- That anything ends: the properties are safety checks.

## Controls

The captain's registered control in `verification/statechart/controls.json` starts in `Leaf` on a ticket whose result is a verdict, with a reviewer's dispatch on record, and steps to `InReview`. `FR28_AVerdictIsNotReviewedAgain` must catch it, and no other frame property reads that step as broken. `run.py --controls` keeps every variable but `state` unchanged on its wrong step, so the step's events are the ones its start state records; `run.py` initializes every variable of `CaptainBase.tla` but `state` explicitly.

`statechart/captain/mutants.mjs` adds thirty property mutants, among them a sub-review sent out without its review's Scope (FR34) and a merge closed with no officer watching CI (FR24): a close before the result is in, a change closed before it is merged, an unproved change returned for its merge, an unwired and unproved change returned from its parts and a second actor on a close (FR24), parts sent out without this ticket's Type (FR34), a real red cut as a conflict sub-ticket (FR35), the writer merging its own change (FR29), a repaired merge's round that ignores its size and a Review ticket taken with no Scope (FR32), a step after a close (FR25), a FAIL with no blocker Bugs filed (FR31), a Review ticket reused and a round after the Bugs that changes its Scope (FR32), a re-plan that leaves the work ticket closed (FR33), a change returned for its merge that lands in Done (FR29), the captain writing the verdict on its own change and a captain's verdict beside the reviewer's (FR26), a FAIL with no blocker (FR27), a verdict sent to review (FR28), a verdict written under another event's name, an officer's proof beside the captain's, a fix of the Bugs that clears the blockers under its proof, the captain's own repair proved by a Bug's holder, and a dispatch that brings in blockers no verdict wrote (FR29), a sub-review that files Bugs and a reviewer that files Bugs with a PASS (FR31), and a PASS round left open that the next reviewer reopens (FR32). Each must be reported broken by TLC.

## Receipts

Each command ran under the gate lock and the agent memory cap, with dydo's managed Java 21.0.8 and TLC (`tla2tools.jar`). The register check, the view check (1,203 distinct states, 9 mismatches), the mutants (with the view check they run first), the properties and `dydo check` ran on review r11's fix, committed at `431456361292f2a9a550ffb4227cb4ec3ff560d9`; the fixes of reviews r4 to r11 change only text and comments, none of the model's logic. The registered controls ran on review r3's fix `b19ad23fdfb9b15b2808b2a3cdc79e4ceb9a49c6`, and the fixes for reviews r4 to r11 left the model logic and `controls.json` unchanged. The statechart tool ran on review r2's fix `09f1ed60`: the later fixes add events to existing steps and no state or step (the view check finds the same 1,203 states and 1,667 steps).

- The statechart tool on the model (`dydo statechart ... --view view.mjs`): exit 0; `TypeOK` and `NoDeadlock` hold; 1,203 states, more than its drawing budget of 500, so it draws no chart.
- The view check (`node statechart/captain/check-chart.mjs`): exit 0. TLC on `Captain.cfg`: 2,014 states generated, 1,203 distinct, depth 14; 1,667 steps checked; the words are the approved words; 12 model states shown as 11 chart states, 42 actions under 23 arrows or inside a state, each arrow's condition holding on every step under it. It prints the nine mismatches for Balazs.
- The register check (`node statechart/captain/check-register.mjs`): exit 0. 123 rows that order the work (part 1: 24 actions and 11 properties; part 2: 22 and 10; part 3: 17 and 6; part 4: 20 and 13) and 46 lines of sources that order no step; all 200 spec rules and 85 other source keys cited; 42 actions and 11 properties each rest on a row.
- The mutants (`node statechart/captain/mutants.mjs`): exit 0. On the model as it stands every property holds (5,928 states generated, 3,798 distinct, depth 22). Each of the 50 mutants is caught by the check it names: 20 by the view check and 30 by the properties.
- The properties (`run.py --machine captain`): exit 0, result pass. `TypeOK`, `NoDeadlock` and the eleven registered properties hold, none missing.
- The registered controls (`run.py --controls`, every machine): harness exit 0, all 32 `control_caught` true. For the captain, FR28_AVerdictIsNotReviewedAgain alone rejects the review of a verdict.
- `dydo check`: 0 errors, 0 warnings.

Output was written under `/tmp/dyd1657-*` and is not kept.

DYD-1721 applied Balazs's nine new chart labels (register W44) and re-pinned the chart's words; the model, its config and the properties are unchanged. On that change, under the gate lock and the agent memory cap: the view check exit 0, with the same 2,014 generated, 1,203 distinct states, depth 14, and 1,667 steps, and no mismatches printed; the register check exit 0, 123 rows and 86 other source keys cited (W44 added); the statechart tool exit 0, `TypeOK` and `NoDeadlock` holding on 1,203 states; the mutants exit 0, all 50 caught. Output was written under `/tmp/dyd1721-*` and is not kept.

## Related

- [The register](../../../statechart/captain/register.md)
- [The captain statechart](../../../statechart/captain/README.md)
- [Who sees what](../../../statechart/captain/positions.md)
