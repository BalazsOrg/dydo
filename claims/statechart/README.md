# The dydo 4.0.0 statechart

These 31 machines model the 4.0.0 spec at `2026-11-20T01:58:55.576Z` (DYD-1225, K1).
The rule IDs on states and arrows refer to that version. A `GAP` marked a move the spec left open.

DYD-1493 retired the skill builder. The role skills and these machines are now edited
separately and can drift. Check skill changes by hand against [the register's sources](../../statechart/captain/register-sources.md)
and [the captain's chart](../../statechart/captain/README.md) (DYD-1437).

## Redraw a chart

1. For each machine, `dydo statechart <abs>/claims/statechart/<machine>/<Machine>.tla --skill <statechart skill> --config <abs>/claims/statechart/<machine>/<Machine>.cfg --view <abs>/claims/statechart/<machine>/view.mjs --out <scratch>/<machine>`, then copy `<scratch>/<machine>/chart.mmd` here.
2. Never commit `tlc.out`, `report.md` or `chart.svg`: TLC output stays out of tracked evidence (N14).

## Charts, in the overview's order

The claim model comes from `81ea4f84ecec92fc69a9d74792e26fc4d6f45fe9`.
The [DYD-1327 TLC run](https://linear.app/bodnar-balazs/issue/DYD-1327#comment-0c3a8f05-50fe-4196-bff0-663af0c4ba02)
used `06b4567902321ef2e6d72688c550b17cc71e233d`, which corrected the Tribunal property
`L18_ExchangeBeforeRuling`. All 31 machines passed the baseline `NoDeadlock` check.

A chart draws fewer arrows than its transitions where several share both ends: their labels are joined with "or"
on one arrow, and a self-loop (a counter step) is not drawn. The states column counts the
machine's own states, not the `GAP` end a chart adds.

| Machine | Folder | States | Transitions | GAPs | TLC |
|---|---|---|---|---|---|
| dydo 4.0.0 (the overview: its nominal path and the branches that return to it) | `overview` | 15 | 22 | 0 | 15 states, 23 steps |
| The retired claim build | `claim-build` | 10 | 14 | 0 | 10 states, 15 steps |
| The nine role skills evaluated | `role-evaluation` | 7 | 11 | 0 | 7 states, 12 steps |
| Host settings and the guard | `host-setup` | 5 | 7 | 0 | 5 states, 7 steps |
| A dydo statechart run | `statechart-run` | 9 | 10 | 0 | 9 states, 14 steps |
| A Project and its coordinator | `project` | 5 | 7 | 0 | 5 states, 8 steps |
| Captain dispatch and return | `dispatch` | 7 | 7 | 0 | 7 states, 10 steps |
| A ticket's status | `ticket-status` | 8 | 11 | 0 | 8 states, 14 steps |
| A step's hops, by Type label | `hops` | 10 | 12 | 0 | 10 states, 15 steps |
| Proof tests and gates | `proof` | 11 | 16 | 0 | 11 states, 19 steps |
| Descriptive docs | `docs` | 10 | 14 | 0 | 10 states, 16 steps |
| The review loop | `review` | 8 | 13 | 0 | 92 states, 155 steps |
| A should | `should` | 7 | 6 | 0 | 7 states, 11 steps |
| dydo merge and its refusals | `merge-command` | 5 | 11 | 0 | 5 states, 15 steps |
| The Merge hop into the feature branch | `feature-merge` | 12 | 18 | 0 | 12 states, 19 steps |
| Survey, board and CI findings | `findings` | 14 | 18 | 0 | 14 states, 21 steps |
| Liveness | `liveness` | 3 | 5 | 0 | 3 states, 5 steps |
| dydo map | `map` | 5 | 6 | 0 | 5 states, 8 steps |
| A need for Balazs (envoys) | `envoy` | 10 | 9 | 0 | 13 states, 20 steps |
| A council | `council` | 4 | 4 | 0 | 4 states, 5 steps |
| The tribunal | `tribunal` | 12 | 13 | 0 | 244 states, 319 steps |
| How the law grows | `law` | 8 | 7 | 0 | 8 states, 11 steps |
| A new DR's slugs checked | `slug-check` | 3 | 3 | 0 | 3 states, 4 steps |
| The DR backfill | `backfill` | 6 | 6 | 0 | 6 states, 8 steps |
| The chief of staff | `staff` | 5 | 6 | 0 | 5 states, 6 steps |
| The landing | `landing` | 16 | 23 | 0 | 293 states, 377 steps |
| The landing's mutation check | `mutation` | 8 | 14 | 0 | 15 states, 29 steps |
| A PR into master | `master-route` | 10 | 14 | 0 | 47 states, 65 steps |
| Safe delete | `safe-delete` | 3 | 4 | 0 | 3 states, 5 steps |
| A file over the token limit | `ignore-entry` | 7 | 7 | 0 | 7 states, 10 steps |
| The adopter update | `adopter` | 7 | 8 | 0 | 7 states, 10 steps |
| **31 machines** | | **250** | **326** | **0** | |

## GAPs: all 10 closed

His walkthrough closed all ten in round 5 (DYD-1082 555a8300), and envoy 5 settled the open parts
(DYD-1195). The machines now draw those moves as arrows. The names below identify the model transitions.

1. Project, Watching → Unheld: idle when Paused, or when no coordinator or other agent runs in it (`Coordination.Idle`).
2. Project, Unheld → Watching: he or the chief of staff starts or wakes its coordinator (`Coordination.Wake`).
3. Ticket status, New → FutureFeature and FutureFeature → Backlog: an unscheduled strategic possibility enters, and only he promotes it out (`TicketStatus.Future`, `TicketStatus.Promote`).
4. Ticket status, New → Backlog: a ticket filed without a contract, Todo once a Wayfinding captain contracts it (`TicketStatus.Filed`, `TicketStatus.Contract`).
5. Landing, Walkthrough → Not accepted → Integrated: his findings become tickets in the same Project, a fix captain re-cuts the branch, and another landing follows (`Landing.NotAccepted`, `Landing.ReCut`).
6. Chief of staff, Day → Muster: the night starts with his muster (`Staff.Muster`).
7. Chief of staff, Night watch → Morning brief: the night ends on his return (`Staff.Morning`).
8. Tribunal, Proposed DR → Declined: the record is deleted, his decline and words go on the raising ticket, and the question returns to its raiser (`Tribunal.Decline`).
9. Role evaluation, Written fresh, Folded and Removed → Changed → Questioned, and the claim build's In review → Edited: a change he rejects at a walkthrough goes to new captains on new tickets (DYD-1195 8661b8f4; `Evaluation.RejectRewrite`, `RejectFold`, `RejectRemoval`, `Rebuild`, `Build.Rejected`).
10. Safe delete, Archived → Live: `dydo archive restore` (DYD-1195 70df9ff8; `SafeDelete.Restore`).

## Notes on the historical model

- **Decided rules with no named signal or performer are arrows, not GAPs.** R29's `MasterRoute.Turn` lands main-bound merges one at a time, both doors through the same pacing and re-check; the spec does not say what signals a PR's turn. L20's `Tribunal.Score` scores his daytime answers and L19's `Tribunal.Wrong` investigates a ruling found wrong; neither rule names who does it, so both arrows carry no actor. K22 does not name who questions a role skill, so `Evaluation.Keep`, `Fold`, `Remove` and `Rewrite` carry none either, and L8 names no one who corrects a failed slug (`Slugs.Corrected`). The law's growth names only "agents" (L9, L13) or no one (L7, L11), so `Law.Departs`, `Mechanical`, `Propose` and `Precedential` carry no line.
- **A need follows the Question stages (H16, H23).** In `envoy`, a need is decided where it arises when obvious and reversible, asked in one line when he is already in the thread, or passed up: its officer, a captain or the coordinator, opens a `research` Question for a fresh captain and waits on it (DYD-1195 317eb49f, 3a854e37). No officer does its homework. The research answers it, opens a `council` child, or opens a `his-call` child that joins the coordinator's HITL queue, onto which the coordinator dispatches one envoy at a time; the next goes only once he has closed the last one's thread, and no "moved on" exit remains (893e1f5b). The council child ends this machine: its route, a call it prepares for him included, is the tribunal's.
- **Host settings' two return arrows are modelling details.** `Host.Pass` (Guarded → Initialised) and `Host.Refused` (Memory denied → Initialised) exist only to keep the guard's per-call loop live; DR 055 and DR 056 decide what the guard does with a call, not a loop.
- **Blockers are routed by kind wherever a review runs (R9).** In `review` and in the landing merge review alike: broken or against the spec to Fix, a security hole to Fix with the security lens first on the next round, fundamental or a new requirement to the officer above (above a top-level captain, a fresh Wayfinding captain re-plans and the coordinator only opens its ticket, H5), and a need for him up the chain at once.
- **The root inquisition captain holds each round.** The coordinator opens the Inquisition ticket; its root captain staffs the round from the roster and the quotas (DYD-1195 6deea8c0), draws a fresh feature map, and holds the round's verdict (N5, S8), which turns blockers into Fix rN (S9) and registers shoulds (S17). Each slice runs Read → Break → Drive, each lens a separate reviewer. Groups over about 10 slices, their sub-captains and the root's seam slices are skill prose, not states: the chart's `areas` counter stands for slices.
- **A Question's call routes after its research.** In `tribunal` (L18, H23), a DR settles the call (`Tribunal.Settled`), or research leads to a `his-call` or `council` child (`Tribunal.HisCall`, `Tribunal.File`). The same children appear in `envoy` as `Envoy.Open` and `Council.Hold`. A council decides an agreed two-way call by day too when it is not worth his time (DYD-1195 87c1e2e6), so `DecidedOvernight` keeps its id and is titled "Decided, provisionally".
- **A decided Question and a proposed DR are different routes.** In the overview a Question decided by him by day, or provisionally overnight, is acted on and never ratified (L19, L20); only an overnight DR-grade call becomes a `proposed` DR, which waits for his ratification (L21, `tribunal`'s Proposed DR → Ratified).
- **CA19, built vs decided.** N10 decides that safe delete covers `~/.t3/worktrees` without breaking T3, and the chart archives a T3 worktree like any other. The built `dydo archive` still refuses every T3-managed target (`T3_RELEASE_UNPROVEN`), owned by DYD-1216.
- **Ticket statuses are system arrows.** The `ticket-status` machine shows status changes. For example, it shows a duplicate should moving from Todo to Duplicate (S17).
- **The landing's 4.0.0 prerequisites** are one counted guard in `landing`: shoulds closed (S18), mutation clean (T12, N15), the purge done (T8), the evidence history rewritten on his click (N14), DYTEST wired in (Y2, Y6), the principle descriptions written (L6), the backfill page passed (L12), the law shipped and the Upgrade note and re-measure (N8), and the statuses Enablement (N9). The tag also waits on guard hardening (N2). Both are self-loops, so the chart does not draw them; the TLA+ module has them.

## What to check today

- **Envoy job skills (H23).** Check the [envoy brief's table](../../skills/roles/officers/coordinator/resources/envoy-brief.md#skills) by hand for each ticket Type and Question stage. [W43](https://linear.app/bodnar-balazs/issue/DYD-1621#comment-bc27c6ec-c4b5-4e71-9c9e-02c99b28bf15) supersedes the `council` row. There is no separate council stage or chair ticket. The convening captain runs `/council` with fresh judges who hold no tickets. It owns the result and records it on its own ticket.
- **Envoy handoff.** The coordinator waits for the last envoy to report and for Balazs to close its thread before sending the next. No build checks the table or the closing instructions.
- **Model properties (K3, K20).** `verification/statechart/run.py` runs TLC against [hand-written properties](../../verification/statechart/README.md), including one for each closed GAP. In `envoy`, `H23_ChildAfterResearch` checks only that `Research` precedes `Queued` or the historical `Council` state. The model has no job skill table.
- **File size (T15).** `bash tools/changed-file-sizes.sh` checks added and changed files against the merge base with `origin/feature/dydo-4-0-0` by default. It skips listed exceptions, prints the five largest files checked and fails above 20,000 bytes (5k tokens).

## Omissions

- **Progress assumption.** Only `liveness` assumes weak fairness on its four healing moves (S24), so its config uses `SPECIFICATION Spec`.
- **Cross-machine synchronisation is not modelled.** Each machine runs alone. The overview links the areas, and a state shared in prose (a Merge hop that is both a `hops` final and the start of `feature-merge`) is two states in two machines.
- **Bounds.** Counters are bounded for TLC only (review rounds ≤ 4, landing rounds ≤ 3, areas per round ≤ 2, re-syncs ≤ 3, landing prerequisites = 10). The spec sets no stop on review rounds (R10).
- **Two-valued choices are nondeterministic.** The tribunal's night, two-way, DR-grade, blocking and agreement flags, a blocker's kind, a master PR's door, and the cloud route's cost are free choices, not modelled causes.
- **Rules cited on states.** R1, H20 and N13 (the push's ticket routing) have no state of their own. N12's carried DRs 055, 056 and 062 have machines (`host-setup`, `statechart-run`). The other carried DRs appear as `N12 DR …` on the states they shape.

## Model coverage of the spec's §2 areas

Both tables map the spec to the machines. A row says where to find a rule in the model.
It gives no assurance that the product implements it. The `claim-build` machine still depicts
the retired builder and its tests.

| §2 area | Machines |
|---|---|
| 2.1 Claims-built skills (K1–K29) | `claim-build` (K20: TLC passed or failed), `role-evaluation` (K22), `adopter` (K18), `dispatch` (K14), `overview` |
| 2.2 Review and merge (R1–R33) | `review`, `hops`, `merge-command`, `feature-merge`, `master-route` (R26–R31), `dispatch` (R12–R16), `landing` (R9, R20, R28), `findings` (R30) |
| 2.3 Statuses and board (S1–S26) | `ticket-status`, `hops` (S3), `review` (S8–S11), `should` (S17, S18), `liveness` (S24), `findings` (S22, S23, S25, S26), `map` (S19–S21, S26), `project` (S14–S16) |
| 2.4 Hierarchy and envoys (H1–H24) | `dispatch`, `envoy` (H15, H16, H18, H19, H22, H23's Question stages), `staff`, `liveness` (H12), `project` (H4, H5, H8–H11), `findings` (H8, H11), `map` (H6), `adopter` (H9) |
| 2.5 Law, councils and tribunal (L1–L23) | `law`, `slug-check` (L8), `backfill`, `council`, `tribunal` (L18–L22), `envoy` (L18, L21, L23: research before a council child), `staff` (L19, L21), `mutation` (L14) |
| 2.6 Tests, gates and the token limit (T1–T23) | `proof`, `ignore-entry`, `mutation` (T12), `landing` (T8, T12) |
| 2.7 Descriptive docs (D1–D11) | `docs`, `landing` (D11), `adopter` (D1, D9) |
| 2.8 DYTEST (Y1–Y9) | `proof` (Y4, Y6, Y7), `findings` (Y1, Y3, Y8, Y9), `feature-merge` (Y4, Y9), `landing` (Y2, Y6), `adopter` (Y5) |
| 2.9 The landing (N1–N15) | `landing` (N5's phases), `mutation`, `master-route`, `safe-delete` (N10), `host-setup` and `statechart-run` (N12), `adopter` (N1, N8, N11) |

## Model coverage of the spec's §4 acceptance checks

| §4 check | Machines |
|---|---|
| 1. The retired builder's file generation, golden tests and shape tests | `claim-build` also shows TLC passing or failing the hand-written properties |
| 2. Nine roles evaluated; survivors rewritten; his approval | `role-evaluation` |
| 3. Seven statuses, auto-close off, the Type labels, the stage and `dr-grade` labels | `ticket-status`, `hops`, `landing` (N9), `adopter`, `envoy` (H23's stages), `tribunal` (L21's `dr-grade`) |
| 4. `dydo merge` enforces R19, R23, R24; the AFK route into master | `merge-command`, `feature-merge`, `master-route` |
| 5. `dydo survey board`, the new findings, `liveness` and its healing; `dydo map` | `findings`, `liveness`, `map` |
| 6. The law layout, slug validation, L3 shipping | `law`, `slug-check` (L8: slug validation), `adopter`, `landing` (N8) |
| 7. Only tests meeting the requirements remain, each with its tag | `proof` |
| 8. The gate set on changed files, the 5k nudge and gate | `proof`, `ignore-entry` |
| 9. DYTEST Mutation ships; the landing's mutation check | `mutation`, `landing` |
| 10. `explains:`, flagged by `dydo check` and `pr-ready` | `docs` |
| 11. The four L1 rules in `writing-docs.md` and the working-tree standard | `claim-build` cites K29. Both documents are now hand-edited. |
| 12. DYTEST wired in behind DYD-1071 | `landing` (Y2, Y6) |
| 13. A clean inquisition round; every should closed | `landing` (Read → Break → Drive per slice), `should` |
| 14. The committed evidence gone from history | `landing` (N14) |
| 15. Guard hardening before the tag | `landing` (N2) |
| 16. Safe delete, T3 worktrees included | `safe-delete` |
| 17. Principle descriptions; the backfill page | `landing` (L6, L12), `backfill` |
| 18. The Upgrade note and the re-measure | `adopter`, `landing` (N8) |
| 19. The roster, `dydo usage`, the envoy skill table, the council resource | `dispatch` (R13, R14), `envoy` (models the order of H23 stages only), `council` (L23) |
| 20. The glossaries take the root-plus-area layout (D9), the plan files gone, the ledger retired | `adopter` (D9), `landing` (D11), `findings` (S25) |
| 21. Walkthrough requirements for the rebuilt skills, including the coordinator, the crew kinds and the implementer, skill-naming dispatch, the spine shape, the inquisition-captain and council-chair resources, and the reviewer toolset | `role-evaluation` (K22's folds), `dispatch` (K14), `claim-build` (K9), `project` (H5), `landing` (N5, R34), `council` and `tribunal` (L23), `envoy` (H5, H15, H16) |
| 22. His acceptance at the landing walkthrough; the spec deleted | `landing`, `findings` |

## The ticket-captain prototype (DYD-1372)

This section describes the former `claims/statechart/captain/` prototype at `c07d4ac36`
(DYD-1295 519126ab). It sat outside the overview's 31 machines and bounded `round` at 4 for TLC.

- A ticket is taken by one move (`Captain.Start`): set In Progress, its kind's resource loaded, teaching `kind` (`change`, `verdict` or `answer`) and `merger` (`holder`, `officer` or `nobody`, by the brief; `nobody` for a verdict or answer), both `unread` before.
- Only a `change` enters a review round or a repair; only a `verdict` seats a round and forms its verdict (`CaptainReviewSeats.Ticket`, `Verdict`), so no path leads a verdict into In review (R34). An `answer` is no verdict; no rule speaks of reviewing one. Only an `answer` goes Waiting → Leaf, parts back (`CaptainResearch.Parts`; H2).
- Only a merging holder has a leaf's own round (`CaptainReview.Other`), a mended head's round, or a repair of a conflict or red gate (`CaptainMerging.Broken`), left only through a review round or to the officer (R19, R21). It never finishes unreviewed (`Groups`, `CaptainFinish.HandOver`): only from Clear (R23).
- A ticket that cannot start goes back from Dispatched: a failed filler (H11), or one another agent holds (`CaptainIntake.Held`; S7).
- A clear round is a state: the rounds end from it; one more round leaves only from it, once (`extra`); a cheap should it leaves is mended once (`mended`; `CaptainRound.Cheap`), never where nobody merges: the holder's new head then gets a round (`NewHead`), not the one more, the officer's to Finishing (`MendedPart`; S17). A blocked round reaches the next only through a Fix (R8), a third only through the checkpoint (R10).
- Only a leaf has a Question state: a splitting captain's is one more child. It is left only to resume the leaf; unsettled, it goes up and stays open, a self-loop (`CaptainNeed.Up`; H16, S10).
- A captain that cannot see its route finds the way before it cuts (H10; `CaptainWay.Fog`): a state left only by cutting the parts in sight, re-entered from Waiting.
- A leaf goes back as `too big, re-cut` (H2), or as a Question its research left neither settled nor the user's (`CaptainResearch.Question`); the user's call goes on as a HITL Question, the research ticket finishing (`Handed`; H23). After a re-cut the officer rewrites the contract and cuts the rest (`CaptainTrouble.ChildReCut`).

The prototype drew 35 of 42 arrows. Six pairs shared one arrow each and the Question's self-loop was undrawn. At fix r4, TLC passed `NoDeadlock` and the properties were hand-written (K3).

| Prototype | Former folder | States | Transitions | GAPs | TLC at fix r4 |
|---|---|---|---|---|---|
| A captain and its ticket | `captain` | 16 | 42 | 0 | 249 states, 403 steps |
