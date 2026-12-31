# The captain's rule register

This register is the closed list of rules that order a captain's work. The captain model (`CaptainBase.tla`, `Captain.tla`) and its properties (`verification/statechart/captain/`) are judged against it, and against nothing else. Written by hand at DYD-1504.

- **Closed.** After its one completeness review, a reviewer judges the model against these rows, not against an open list. A rule found later is added to the register first, in its part's file ("Its rows" below) with the next free ID. The row cites where the rule comes from, and the date it was found. Only then do the model and its properties cite it.
- **Its one completeness review** was DYD-1504's review r1 (Codex `gpt-6.2-sol`). The rows it found missing are in, each marked "found at review r1". Rows found later say so the same way ("found at review r2").
- **Every source line is here.** Each rule of the sources is either a row that orders the work, or a line under "Not an order" with its reason. `check-register.mjs` fails when a spec rule ID or a source key of [the sources](register-sources.md) appears in no row.
- **Precedence.** When sources conflict, his latest recorded words win, then the spec, then the decision records (C1, W11). "Conflicts settled" at the end lists each case.

## Marks and parts

A row that orders the work has one mark:

- **action**: the rule says what step the process takes, who takes it and when. The model has an action for it, and the action's comment names the row.
- **property**: the rule forbids or requires an order across steps (never, only, before, after, at most). The properties module has a property for it, named after the row; it reads the event record.

Every row belongs to one part of the model. Its ID prefix names the part:

| Prefix | Part | Its chart states | Its rows |
|---|---|---|---|
| FR | 1, the frame (DYD-1504): the chart's arrows, and what holds across all parts | all | [register-frame.md](register-frame.md) |
| IQ | 2, intake and Questions | Dispatched, Taken, Leaf, Asking; a Question's stages and its council | [register-intake.md](register-intake.md) |
| SP | 3, the split | Cutting, Waiting | [register-split.md](register-split.md) |
| RM | 4, review and merge | InReview, Fixing, Merging | [register-review.md](register-review.md) |

**Built as** names the actions and properties that carry the row. For part 1 they exist now. For parts 2 to 4 the row says `owed`, and names the frame's placeholder action where one stands in. The part that builds the row writes its names in that column.

## Not an order

Each source line below orders no step of a captain's run, or is carried by a part's row only in part. The reason says which.

| Sources | Why it orders no step of the captain's run |
|---|---|
| K1, K2, K4, K5, K6, K7, K8, K9, K10, K11, K12, K13, K15, K16, K17, K18, K19, K20, K21, K23, K24, K25, K26, K27, K28, K31, K33 | The claims generator, its build, tests and the shape of the skills it built. The generator is deleted (W16, DYD-1493); none of these names a step a captain takes on its ticket. |
| K3 | How the twin's properties are written: by hand, from the rules, never from the model. It orders this register and the properties module, not a captain. |
| K22 | Which role skills exist and are rewritten. Its line on who takes a rejected change (the agent with the context, or a fresh one after repeated failure) is who holds a sub-ticket, which the model cannot see; RM8 and SP15 carry the steps. |
| K32 | How sharp a skill line is: a quality of the text, checked by reading. |
| R1 | The principle behind review placement; R2 and R6 carry its steps (SP11, SP17, RM1). |
| R3 | What a review judges, inside the round: its content, not a step. |
| R7 | Which tools a reviewer uses, inside the round. |
| R13 | Which model holds which seat: who the agents are, which the model cannot see. Its usage balance is SP23. |
| R16 | Its splitter's own small change is superseded by his later words (see "Conflicts settled", 1); its no-self-review sentence is FR26. |
| R28 | Release tags are his, per Project: the landing's, not a captain's run. |
| R32 | The shape of commits and merges: not observable as a step. |
| S5 | Linear's statuses: setup. |
| S14, S16 | The spec and the contract: documents. The spec's refinement is IQ23. |
| S18, S19, S20, S21, S22, S23, S25, S26 | The landing's should check, `dydo map`, the board, the survey and its findings, the lane ledger: views of the record, no step. |
| H4, H5, C9 | The coordinator and the map holder: their own machines. Their steps on a captain's ticket (the turn, the envoy, opening a Wayfinding ticket) are in IQ4, IQ18 and RM24. |
| H6, H7 | Where his attention lands, and the chief of staff's list: no step of this run. |
| H9 | The release harvest: the map holder's. |
| H13 | Sub-captains are allowed with no cap, and bad nesting is a finding: a part is a captain on its own run (SP3). |
| H15 | What an envoy is: a ticket captain on a HITL ticket. The his-call steps are IQ18 and IQ19. |
| H19 | The envoy brief's seven slots: a brief's content. |
| H20 | dydo builds only what the host lacks: a build rule. |
| H21, C21 | The work never stops for usage, and no usage limit goes to him: the model has no usage limits. |
| H24 | A question to him names what each DR says: a question's content (IQ15). |
| L1, L2, L3, L4, L5, L6, L7, L8, L9, L10, L11, L12, L13 | The law: its axioms, principles, case law, slugs, layout and gardening authority. A call above a captain's job goes up as a Question (IQ9); the law's content is not a step. |
| L16, L17 | A heavy PR's Review is a council, the landing merge review a Merge-confidence council. This happens inside the round (SP19). |
| T1, T2, T3, T4, T5, T6, T7, T8, T9, T10, T11, T13, T14, T15, T16, T17, T19, T20, T21, T22 | What tests are for, the gate set and the file token limit: the content of the gates a ticket runs. RM14 carries the gates' result. |
| T12 | No ticket or merge waits on mutation: nothing in the run waits on it, so the model has nothing to draw. |
| D1, D2, D3, D4, D5, D6, D7, D8, D9, D10, D11, D12 | Descriptive docs and the glossary: content. |
| Y1, Y2, Y3, Y5, Y6, Y7, Y8 | DYTEST's repo, readiness and CI app. Y4 is in RM14 and Y9 in RM18. |
| N1, N2, N3, N4, N5, N6, N7, N8, N9, N10, N11, N12, N13, N14, N15 | The landing and the release. N5 and N12 give the Inquisition method inside the Review (SP2, SP19). |
| C1, W6, W11 | The order of truth, and his ruling that the page the key ideas came from was temporary: how agents rank records, not a step. |
| C17, W12 | "Mechanical": a quality of the process as a whole. Its "who sees what" is `positions.md`'s, checked by reading. |
| C18 | Each agent gets only the skills its position needs: `positions.md` says what, and it is checked by reading. Its dispatch step is SP3. |
| C22, C23, W1, W2, W17 | What the twin is: the comprehensive model and the simple view, checked against each other by `check-chart.mjs`. They order the twin, not a captain; W1 also names process logic (RM5, RM10, RM13) and W2 approves the arrows (FR1-FR23). |
| W5, W7, W8, W13, W14, W15, W16, W18, W19, W21, W22, W23, W26, W29, W31 | Rulings on the skills, the generator, the recipe, the roster text and the coordinator: no step of a captain's run. |
| W43 | The council as a `/council` skill came after DYD-1657's model was cut (coordinator, 2026-12-02: model it only if it fits). It does not: IQ13 and IQ15 to IQ22 still give a Question's council stage, a council child ticket and its chair, which W43 replaces with a mode of operation whose judges hold no tickets. Those rows stand as they were until a ticket of their own rewrites them. |
| W45 | Who changes the chart's words: a relabel a recorded ruling makes due is the model changer's, re-pinned in `check-chart.mjs` and listed old → new in the PR body; other new wording is his. It orders the twin's upkeep, not a captain step. |
| W40 | Where process and craft text live: `ticket-captain` and its resources for process, the craft skills for the work, and the craft skills for native helpers too. It orders which text each position gets, `positions.md`'s, checked by reading; no step of a captain's run. |
| G3 | How native helpers are briefed: a helper holds no ticket. |
| G4 | That self-review is checkable from the record: a survey check, which FR26 makes a property here. |
| G7 | When nits are read: the landing's. |
| G9 | Issues surface during charting and wayfinding, before implementation: a goal for the Wayfinding captain's cut (SP5). When a need arises is inside a state; the model lets one arise wherever a captain works (IQ9). |
| G11 | Superseded with R16 (see "Conflicts settled", 1). |
| G13 | Proposed for the council in session F and not adopted there: L16's four uses do not include it. |
| G14, G16 | One Project's plan, not a rule of the process. |
| G17 | The law's gardening order: not a step of this run. |
| G18 | A skill's edge-case appendix: its shape, now under H16 and the "When things go wrong" section. |

## Conflicts settled

1. **A splitter's own small change.** R16 lets a captain that splits author a change too small to need its own review, and G11 records it as a leaf step with no Implement hop. His later words say a captain that splits only orchestrates (C5): `AGENTS.md` as he accepted it (K34), with "or you just orchestrate and leave the writing to others completely" (DYD-1295 DECIDED). His later words win: SP1.
2. **Revert of a one-way change.** R22 has a real red after a merge reverted at once. G12 limits revert to two-way changes, and R27 gives a one-way PR a recovery plan. Read together: a real red on a two-way merge is reverted (RM18), and one on a one-way merge follows its recovery plan, then a repair and a rule (RM27, with R30); RM19 holds the limit.
3. **A Question's stages.** An agent ruled at DYD-1454 that the stages draw nothing, reading the simple chart as the whole process. His later words (W1) make the twin hold all the logic, and H16, H23 and L18 give the stages: IQ13 to IQ22 stand.
4. **One more round, the checkpoint, the cheap mend.** An envoy read them out of the process (DYD-1440 `83827d42`, withdrawn the same day); W1 puts them back: RM5, RM10, RM11, RM13. The wording approved on 12 December (DYD-1619, `ebbc4dc4`) clarifies R10. Count FAILs, so a PASS can put the checkpoint on a later Review.
5. **Who opens a Question.** The approved chart's comment says only that a call becomes a Question. H16 has the receiving officer open the Question for a need passed up. Balazs's later ruling on DYD-1554 (2026-11-29) keeps that for a level-0 captain only: a captain at level 1 or more opens its own Question under its ticket, and a receiving officer opens one under the level-0 raiser's ticket (IQ9, SP13, RM6). A research Question's captain also opens its own council or his-call child (IQ15, H23).
6. **A flake.** Grilling C (its section C6) had a Bug filed for a flaky gate. R22 and Y9, later, count it as a DYTEST result and make a ticket only when it repeats: RM18.
7. **A fix between every two rounds, and one more round after a PASS.** R8 says both. Grilling B (its section B6) gives the first its reason: "Never re-review an unfixed version." Read together, the fix comes between a round with a blocker and the next round, and the one more round after a PASS has nothing to fix: RM4, RM5. Found at review r2.
8. **What the round after a fix looks at.** R8 and DR 065 decision 7 ask for a full-lens round, "not only at the fix". His later ruling on DYD-1633 (W34, 2026-12-02) scopes it: the fix's own diff at every lens of its scope, and for each blocker every other place in the head where the same problem can occur. His later words win: RM4, RM8.
9. **The Fix ticket.** R8, S9 and W32 send a FAIL's blockers to one Fix rN ticket, and the Severity `blocker` label and DR 058 keep a blocker inside the FAIL, never a ticket. His later ruling on DYD-1621 (W36, 2026-12-02) makes each blocker a Bug under the ticket judged, sends that ticket back to In Progress, and makes each round a new Review ticket; there is no Fix ticket. His later words win: FR17, FR20, FR21, FR31, FR32, RM6, RM8, RM9, RM26. The chart's words that named a Fix were mismatches; his new words replace them (W44).
10. **A seat never delegates.** R34 and W24 make a review's seat a leaf that never delegates. His later ruling (W35) lets a sub-review split again, by the captain's call, pooling its children's findings; only the root gives the verdict. His later words win: SP2, SP19, SP20, FR31.
11. **The Merge hop.** R18, R20 and S12 make each merge a Merge hop, and a conflict went to an implementer by a Fix. His later ruling (W38) retires Merge as a type: a change is Done only when merged, and its own captain resolves a conflict, with a Leaf evidence check or a Ticket review when big. His later words win: FR9, FR16, FR23, FR24, SP16, RM15 to RM18, RM23. Who sets a returned change Done once it is merged is not in his words: the model ends the captain's run at `Returned` with the ticket open and decides nothing more, and the gap is filed (DYD-1660).
12. **Hop types and the Inquisition Type.** His DYD-1195 ruling of 2026-11-18 added hop types to the Type group; an Inquisition was its own Type. His later rulings (W37, W39) retire both: a part carries its parent's Type, Review is a Type with one Scope label, and an inquisition is a Review at Inquisition scope. FR30, SP3, SP11, RM33.
14. **Who merges.** R21, R25 and the earlier frame had the captain of a change run `dydo merge` itself, and DYD-1657's first model kept that. His ruling of 2026-12-01, kept on 2026-12-02 (W42), takes the button from the writer: the writer makes the change mergeable and hands it back In Review, the officer opens the Review beside it, oversees the merge by RM14 and sends an unclean merge back to the writer. After a PASS on any target, only the user merges one-way or reserved PRs. The writer's officer merges the rest. The chart's Merging label reflects DR 061 of 2026-12-14 (W45). His later words win: FR8, FR15, FR18, FR23, FR32, RM1, RM15, RM17, RM20; the chart's "it merges it", "it merges them" and "Merging its change" were mismatches; his new words replace them (W44).
13. **Who wayfinds.** H4 and IQ23 gave the spec's reconciliation to the map holder's Wayfinding captain. His later words (W41) make wayfinding a dedicated captain's job, and the coordinator only orchestrates and makes no call: IQ23, SP5.
