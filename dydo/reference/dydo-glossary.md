---
area: reference
type: reference
---

# dydo Glossary

The locked vocabulary for dydo's Linear-native work model, durable knowledge, and agent execution.
Project-domain terms belong in the root [glossary.md](../glossary.md) and the area glossaries it lists.

## Linear work graph

- **Initiative** - an optional workspace-level goal spanning independently meaningful Projects.
- **Project** - a bounded product or technical outcome owned by one Linear team. The Linear Project
  and its tickets are its plan.
- **Milestone** - a meaningful checkpoint inside a Linear Project, a chunk of work where a drift
  from the user's intent would show. The map holder places few; every delivery ticket belongs to
  one, and each has a Walkthrough Ticket. The first is the **walking skeleton**, the rough
  foundation the Project is built on; the landing is the last.
- **Ticket** - A ticket is a step on the Project map toward the destination, sized to what one agent can handle within its context. At a Project's top level stand only its outcomes, each a small project of its own with its tickets below it.
- **Task** - the role a captain-held ticket plays on a Wayfinder map; a name for that role, not a
  separate Linear Type.
- **Sub-ticket** - optional decomposition when child tickets need independent tracking.
- **Lane** - an ordered run of tickets one owner moves forward in a Project; it serves the Project's
  deliverables. The lane ledger is retired (S25). Distinct from a Lane Sub-ticket, a captain's parallel child ticket.
- **Filler** - small, ready work for spare lanes. The coordinator aims for four active lanes across
  the board. A ticket captain aims for two and draws filler only from open shoulds under its own
  ticket. Both targets are soft (H10).
- **Papercut** - one small thing that slowed an agent down.
- **Cycle** - an optional team capacity timebox, orthogonal to Projects.
- **Label** - restrained cross-cutting routing metadata, never a shadow work-type hierarchy.

## Fog and Question Tickets

- **Fog** - the unknown unknowns: relevant uncertainty not yet sharp enough to state as a question.
  The rule is *fog → discovery → Question Ticket*. Search the Project spec, any applicable feature
  spec, the Decision index, the ticket's own links, the root glossary, the relevant area glossaries
  and the code. File only what that leaves open.
- **Question Ticket** - a Linear ticket of Type `Question` carrying one open call, resolved into an
  **answer** on the ticket. A captain opens it under its ticket. A coordinator's own Question goes
  under the outcome it serves. For a level-0 asker, the officer opens it under the asker's ticket.
  If the officer knows the answer and no researcher is assigned, it records the answer and source
  there without dispatch. Otherwise a researcher answers, convenes a council or routes a user decision
  to the coordinator's HITL queue (H16, H18, L18; DYD-1195 317eb49f, 3a854e37, 87c1e2e6).
- **Council** - a mode of operation, the `council` skill: fresh judges from different model families,
  holding no tickets, each weigh one question alone, debate it and reach a verdict. It reviews a heavy PR or the landing,
  scores what no check can, decides or prepares a call, or judges a disputed ruling. The captain who
  convenes it owns the result and writes it on its own ticket. A Question at stage `council`, Mode
  AFK, is one whose captain convenes it (L16, L23, H23; DYD-1195 ea16ea28; DYD-1649).
- **Tribunal** - a council on a hard call, by the `council` skill's Decide and Prepare (L18, L23). Its members are two judges from different
  families, who take sealed positions on a neutral case file, then exchange once; the chairing
  captain is not a member (L18). Judges who agree on a two-way call that is not DR-grade decide it;
  otherwise the call is prepared for the user (L18, L20). A one-way or DR-grade call is always
  prepared, except overnight, when both judges agree on a two-way, seriously blocking DR-grade call:
  that one becomes a `proposed` DR (L18, L21). A decided Question is provisional: acted on, never
  ratified (L19). The user ratifies only a `proposed` DR (L21).
- **Frontier** - the open, unblocked, unassigned map tickets: the edge of what a Project knows.
  Linear's own blocking relations and assignment render it; there is no separate navigation object.

## Knowledge and contracts

- **Axiom** - a truth or value the law builds on; not questioned or second-guessed; it changes only if the world it assumes changes.
- **Principle** - a value judgement that follows from an axiom or a broader principle, and can lose to another value in a given case.
- **Case law** - the DRs and case studies that show how the law was applied.
- **Case study** - an optional git record of a Question, grilling decision or idea that shaped the law.
  It links its source and becomes precedent only with the project owner's approval.
- **Decision** - a choice recorded in a Decision Record because it is hard to reverse, surprising
  later, and the result of a real trade-off. Tickets carry questions, Decision Records carry
  decisions, and the two are linked rather than copied.
- **Feature spec** - a temporary current anchor for shared multi-ticket behavior, kept as a Linear
  document on its Project; the [spec convention](./feature-spec-convention.md) owns its lifecycle.
- **FutureFeature** - an unscheduled strategic possibility recorded as a Linear ticket, distinct from
  a generic idea or delivery contract. It stays in `FutureFeature` until the user promotes or cancels it.
- **Assimilation brief** - the durable account of what changed, what was learned, and what remains.

## Roles and skills

- **Skill** - an authored native skill folder: methodology and resources any session loads when the
  work needs it. A skill that carries an identity is a role; every other skill sorts by subject into
  `engineering` (the craft) or `productivity` (thinking, writing and moving work along with the user).
- **Role** - a skill that carries an identity: an officer.
- **Officer** - a role that holds something and never switches: the ticket-captain, the default
  officer, holds a ticket; the coordinator holds a Project, and every open Project has one (H4, H5);
  the chief-of-staff holds the board. A session or agent has at most one officer role; a captain never
  becomes a coordinator or the reverse.
- **Coordinator** - the Project's officer. It decides mechanically only: it keeps the lanes full,
  watches liveness, paces merges and routes every judgement out to a fresh agent's ticket (H5;
  DYD-1082 1bc04dce change 9). It behaves the same day and night (DYD-1195 33520d6c).
- **Envoy** - a ticket captain on a HITL Question, Grilling, Walkthrough, Prototype, Wayfinding or Enablement
  ticket, loading that job's skill (H15, H23; DYD-1082 1bc04dce change 10).
- **Map holder** - who holds a map and charts it: for a Project, the captain on its governing
  Wayfinding ticket, who does the deciding while the coordinator keeps things on track
  (`wayfinder`; DYD-1621 f3449013, DYD-1663); for a ticket, its captain.
- **Native helper** - a native sub-agent a captain starts for a lookup or side work. It shares its
  captain's checkout, holds no ticket and loads no role; its captain commits and answers for its work.
- **Agent** - a native-platform instance of a spawned role: a Ticket Captain that the coordinator, a
  captain or the user's session keeps in flight. Every agent dispatched onto a ticket is its captain.
- **Method** - a plain skill used inside other work, carrying no identity of its own: co-thinker,
  grilling, wayfinder, domain-modeling, codebase-design, diagnosing-bugs, tdd, prototype, show-me,
  writing-for-agents, writing-for-humans, papercut, wizard, overnight-mode, maintain-verification-skill,
  maintain-formal-verification-skill, statechart, author-principles, tech-principles, council. These load only when the user asks: to-project, to-ticket,
  in-your-own-words, catch-up, teach, handoff (to continue a conversation in a fresh thread)
  and walkthrough (also at the map holder's Milestone and landing steps).
- **User command** - a skill only the user invokes by name, never reached for by a model:
  grill-me, grill-with-docs, bro, improve-codebase-architecture, create-verification-skill,
  create-formal-verification-skill, update-dydo, retro, to-spec.
- **Rubric** - the one named standard a reviewer judges a candidate against: code or docs (D6). A
  spec gets no review, only an optional scout pass that returns Questions (R4).

## Execution and proof

- **Supersymmetry** - a captain's ticket is a Project one level down: the same Types, statuses and
  chain hold at both levels, and only the map holder changes.
- **Reviewed intent** - the rule that implementation begins only from an independently reviewable
  contract: an atomic ticket, or a Project's tickets with their applicable feature specs and Decisions.
- **Scenario** - one acceptance criterion at the product's boundary, written in Gherkin in the
  ticket's feature files, where the ticket's contract calls for Gherkin. It is contract: the captain
  decides the set, and it is wired without weakening it; a change to it is a contract amendment.
- **Gate** - any explicit pass/fail checkpoint.
- **Ticket review** - an independent reviewer's verdict on one candidate against one named rubric,
  before it merges. FAIL means at least one blocker; PASS means none, and may list should and nit
  findings. There is no unlabelled note: every finding carries a severity and is answered.
- **Severity** - the label on every review finding (DR 058); a ticket born from a finding carries
  it as a Linear label in the `Severity` group. A `blocker`: a problem so bad that it needs fixing
  now; only a blocker FAILs a review, and each becomes a `Bug` under the ticket the review judged.
  A `should` needs a fix that can wait. The root reviewer files it as a Bug under the same ticket.
  The writer may fix it now if it is quick, cheap and fits the change. That needs proof and fresh
  review. The parent can merge with open shoulds. A Project lands only once each is
  `Done` or closed with a reason. A `nit`: an observation that gets a ruling, and may need no fix at
  all; a case no real user would hit, and that would do little harm if one did, is a nit, and a
  hostile user is a real user. A nit is fixed only when the fix costs next to nothing, never with a
  refactor or new code; a reviewer rules each one, it is one line on the ticket's record, and the final walkthrough
  lists each that needs no fix with its ruling, bringing the user only rulings already made (one
  ruled to need a fix becomes a `should`, listed as one); an inquisition's nits go on
  its round's nit ticket instead (DR 059). The captain fixing a finding checks its label against
  the source; a label it disputes it leaves unfixed and writes on the finding's ticket with its
  evidence, and its officer records any change and its reason.
- **Merge review** - kept only at the landing, as a Merge-confidence council on the landing
  candidate before the user's walkthrough (R20, L16, N6). A merge into the feature branch has none;
  the combined gates on the merge SHA and hosted CI prove it (R18).
- **Inquisition** - a Review before landing, run by the ticket captain's `resources/inquisition.md`.
  The root draws the map, conducts the round and rules on findings. Even for a small map,
  a group captain sends a separate reviewer for each applicable lens on each slice.
  A writer delivers the record. Rounds repeat from zero until one finds no blocker and no
  should (N5, N12, DR 059).
- **Round** - one Inquisition, started from zero with a fresh feature map, never a recheck of an
  earlier round's findings; each round has its own Bugs and nit ticket.
- **Slice** - one small piece of the feature map: a feature, or a seam where features meet (N5).
- **Feature map** - the slices the root inquisition captain draws from the landed diff, posted on
  the Inquisition ticket (N5).
- **Lens** - in an inquisition, one of Read, Break and Drive, run on a slice in that order, each by
  its own reviewer (N5, R34). **Read** hunts what neither a test nor a drive would catch; **Break**
  decides hypotheses with its own proof tests on a proof branch; **Drive** runs the slice's
  journeys through the project's verification skill. A prose slice gets Read only (N12). "Phase"
  names only a role spine's job phases (K9).
- **Findings register** - the round's record on the audit branch, one row per
  finding with its severity, proof, sightings and disposition, pushed after every return.
- **Sighting** - a further place and proof of a finding already in the register; the same bug seen
  twice is one finding with two sightings.
- **Verification gap** - something a user can do that the project's verification skill cannot;
  Drive reports it as a should. The root reviewer combines sightings and files one Bug for
  `maintain-verification-skill`.
- **Patch lane** - a proven, well-defined blocker or should whose fix the inquisition prepares
  mid-round on its Bug's own branch, reviewed once in the Bug's chain. The Bug stays assigned to
  the root captain until the patch is attached or its absence explained, then becomes pickable.
- **Nit ticket** - one ticket per round, linked to its Inquisition. A nit needs no proof.
  The root rules on each one, and the Project's
  final walkthrough brings the user the rulings already made.
- **Group Sub-ticket** - a sub-review at Inquisition scope for about ten slices or fewer.
  The root gives the seams between groups their own sub-review and combines the results (N5).
- **Wiring** - combining parts that have passed their own checks into one change.
  Each part keeps its own **Ticket**. The parts share a pull request, review and merge.
- **Merge** - a change is Done only when merged. After a PASS on any target, only the user merges one-way or reserved PRs.
  The writer's officer merges the rest. A merge holds
  when hosted CI is green on the merge SHA and, for source the project has DYTEST cover, DYTEST has a
  green receipt on the merge tree.
- **Release** - a captain records a resume SHA, pushes its branch and cleans up worktrees it or its
  sub-captains created. Leave the thread's worktree to T3. The captain returns the parent to `Todo`,
  unassigns and wires any blocker. A dead session has no final push.
- **Review block** - a top-level comment on the Review ticket. Alongside the PASS or FAIL line,
  record the full candidate and base SHAs, Scope, checks, each due lens and every seat (model and
  provider, even for a helper with no findings), and each finding with its severity.
  See “Give the verdict” in `skills/roles/officers/ticket-captain/resources/verdict.md`.
  A PASS binds one candidate and contract. A change to either calls for fresh review.
  The PR body carries only the PASS line naming the Review ticket (R17).
- **Evidence** - a commit, PR, test result, review verdict, or audit artifact linked to a ticket; it
  is not another work item.
- **Working-tree standard** - the shared rules for opening a feature branch, claiming a ticket by
  assignment, keeping one writer per worktree, and cleaning up after the merge. It lives in
  [working-tree-standard.md](../guides/working-tree-standard.md), so no agent invents its own habits.
- **Worktree** - Git isolation for implementation; the host owns where it lives.
- **HITL** / **AFK** - whether producing the work requires live human participation. They are not work
  types or acceptance states.

## Retired PM terms

These words survive only in older documents. Campaign, Sprint, Slice, backlog item, and the
separate observed-problem Issue are not dydo 3 PM objects: use the Linear Initiative, Project, and
ticket where work is live, though a slice may still name an implementation technique or an
inquisition's slice. Tier-1
manager, orchestrator, and the run-sprint workflow (internally
run-issues) gave way to the officers - a Ticket Captain owns one ticket, and a coordinator
holds each open Project. The Project Planner gave way to the map holder, who charts with
`wayfinder` (DR 051). Hat and worker are retired too (DR 050): a session keeps the role it was given and loads skills
as the work needs them. Issue planner and test-writer gave way to `code-writer`, which on 2026-09-21 also absorbed the
specifier, implementer and hardener chain that briefly replaced it (DR 047, amended by DYD-222). Its
phases and the Issue-resolution plan it posted retired on 2026-09-23 (DR 046, amended by DYD-230):
the captain's contract is the ticket's only contract text. The `Specifying` and `Hardening` statuses
and the tightening or hardening pass retired the same day (DR 047, amended 2026-09-23): a spec review
then showed `In Review`, which 4.0.0 retired too. Wayfinding map, Waypoint, and the Frontier they defined are gone: a Project's map is its
Linear description, and frontier now means the map tickets above. Workflow retired with the old inquisition harness. Hop retired on 2026-12-02 with the Implement,
Fix, Blocker and Merge tickets (DYD-1621): a part carries its parent's Type, a review blocker is a
`Bug`, and a change is Done only when merged. Inquisition became a ticket Type with the
filing outcome above, and is now a Review at Inquisition scope (DYD-1621); its parts and lenses, its proof-only code-writer and its separate record
Feature gave way to the area map, its phases and its own record (DR 059); the area map, areas and
phases then gave way to the feature map, slices and lenses (N5). The 2026-11-19
walkthrough renamed or retired four roles (DYD-1082 1bc04dce changes 4, 5, 7, 9): the admiral is the
coordinator; `code-writer` and `docs-writer` are one `implementer`; the inquisitor kind is gone, its
phases now reviewer lenses; `what-would-balazs-do` retired into the ticket captain's council-chair
resource. The crew kinds then retired too (DYD-1558): `implementer`, `reviewer`, `research` and
`scout` became the ticket captain's Change, Verdict, Findings and Answer resources with the
`implement`, `review` and `research` skills (DYD-1619), every
agent dispatched onto a ticket is its captain, and a lookup goes to a native helper. None of these
words creates a file, command, lifecycle, or Linear type.

## Related

- [Working-Tree Standard](../guides/working-tree-standard.md) - Branches, claims, worktrees, cleanup
- [Project Glossary](../glossary.md) - This project's root domain glossary, listing its area glossaries
