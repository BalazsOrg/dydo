# The captain's rule register: sources

The records [the register](register.md)'s rows cite, each under its key.

## Sources

**The spec.** `Spec: dydo 4.0.0` (Linear document `8bc07731-1edc-40f4-a1f1-41279e70db30`, updatedAt 2026-11-22T02:27:46.083Z). Its rules are cited by their own IDs: K1-K34, R1-R34, S1-S26, H1-H24, L1-L23, T1-T23, D1-D12, Y1-Y9, N1-N15. Sections 1 and 3 to 6 (goals, out of scope, acceptance checks, drift, open questions) hold no rules of their own.

**The key ideas**, each with the record it rests on. `dydo/core.md`, a temporary page of the 4.0.0 rework, first gathered them, and it retired with the rework (W6). A rule below is in this register's words; words in quotation marks are quoted from the record named beside them. C0 was the page's line about itself, and went with it.

| Key | The rule | The record it rests on |
|---|---|---|
| C1 | The axioms and principles are always a good source. When records disagree, his latest recorded words win, then the spec, then the decision records | W11; his corrections on DYD-1436 ("are always a good source"); DR 051 decision 1: "the latest word wins" |
| C2 | A stale record is a weed. When you find one that a later record contradicts, fix or retire it in the same piece of work | W10: "Then the stale one should have been killed earlier. This is the idea of gardening and "pulling the weeds"." The words *in the same piece of work* are this register's own reading of W10. No record of Balazs's says them |
| C3 | A ticket is one thing, done exceptionally. Its holder owns its outcome, and it is done when its contract is met | DYD-1295 `d0176ab1`: "You own it.", "Each agent does one thing, But it does it exceptionally."; `7b3d2e3e`: "It's done when it's contract is met. Period."; K34 |
| C4 | A ticket is the right size when one agent can hold it: about 100k tokens of context. Work that needs the same thing understood belongs to one agent | DYD-1295 `df6a785e` ("100k-ish context window"), `3fb363e3`; K34, S2 |
| C5 | Every agent dispatched onto a ticket is its captain. It either does the work itself, with native helpers, or splits the ticket and only orchestrates | DYD-1295 `32cc5599`: "Each dispatched agent (which is not a sub agent) basically becomes a captain."; `df6a785e`: "You either orchestrate a little (native ones) and write stuff yourself, or you just orchestrate and leave the writing to others completely."; K30, K34 |
| C6 | A captain that cannot see the route to the spec finds it one manageable part at a time. It does not cut the whole at once | W28; H10 |
| C7 | An agent decides what its ticket makes its job to decide: a reviewer its verdict, a Wayfinding captain the cut, a Question captain its answer | W3; his corrections on DYD-1436; K34, H4, H16 |
| C8 | Outside its job, a captain decides only obvious, reversible calls. Any other call becomes a Question ticket for a fresh agent | DYD-1295 `519126ab`: "it rules only on easy calls. For more complex one it creates a sub captain to investigate and answer the thing."; K34, H16; who opens it: DYD-1554 `99e681f5`, `e5f7bd1d` |
| C9 | The coordinator decides mechanically only: it sequences, restarts dead lanes, paces merges and opens the tickets the plan names. It makes no judgement calls | H5; W41 |
| C10 | An agent verifies its own work wherever it can: it runs it, drives it, shows the receipts. It never judges its own work: the verdict is another agent's | His corrections on DYD-1436: "but they're expected to verify it if they can"; R5, R33, K29 |
| C11 | Balazs decides anything one-way (a merge that a revert cannot undo), release tags, the model roster, and every call that is his to make. An agent brings him a question with every option, each option's trade-off, and its recommendation | R27, R28; R13, W29; W3; his words on DYD-1402: "you shown me a question I've never seen and only given me one recommended answer" |
| C12 | A **blocker** is a problem so bad that it needs fixing now | W9 |
| C13 | A **should** is a problem that needs a fix, but the fix can wait. It may be better fixed with other work, or a later refactor may solve it | W9 |
| C14 | A **nit** is an observation that gets a ruling. It may need no fix at all | W9 |
| C15 | A review's verdict is FAIL when it has at least one blocker | R11; DR 058 decision 2 |
| C16 | A verdict is not reviewed again | W33; R34 |
| C17 | Mechanical: easy to follow, hard to get wrong, and when it does go wrong it heals itself or does little harm | W12 |
| C18 | Each agent gets only the skills and context its position needs. The dispatching agent names those skills in the brief | W12, W20 |
| C19 | Review where it has high impact: early enough that wrong work is not built on, late enough that the system can be observed | R1 |
| C20 | A problem outside your ticket goes to your officer. What matters is that it surfaces | R5 |
| C21 | The work never stops for usage limits | H21 |
| C22 | The statechart is the digital twin of the process the role skills describe. It is written by hand. Every skill file is checked against it, and it shows exactly who sees what | W1, W12, W17; his corrections on DYD-1436: "as a "digital twin" for the system outlined in the role skills"; DYD-1437 |
| C23 | The chart for a captain and its ticket is in `statechart/captain/` | DYD-1439 |

**His recorded words**, on DYD-1440 (2026-11-22), DYD-1372 (DECIDED, 2026-11-21), DYD-1633 (DECIDED, 2026-12-02), DYD-1621 (DECIDED, 2026-12-02) and DYD-1657 (2026-12-02), by comment and item:

| Key | Where | His words, or what he settled |
|---|---|---|
| W1 | DYD-1440 `7a1eac3b` | "there is also the comprehensive version, which should indeed include all the states and all the logic. So It actually serves as a model, a digital twin, so that we can check if a behavior or the process is faulty by design. And leaving out logic like third review or something else is actually a mistake. because that is part of the process being modelled." The checkpoint after a third FAIL, the extra round after a PASS and the cheap should fixed in place are process logic. |
| W2 | DYD-1440 `e055979e` | "Okay, I like this statechart. This looks good." (`chart.mmd` as committed at `8077c474`) |
| W3 | DYD-1440 `83827d42` | "Unless it's their job to decide a thing. Because then they decide that." |
| W4 | DYD-1440 `9fd14c67` | "I don't know what these stand for. So how do you expect me to rule on things without context?" (fault class DYD-1490: a question to him names things in plain words) |
| W5 | DYD-1440 `d06e13ad` | "go ahead (deleting the generator is definitely the right call)"; "Not now". Fault class DYD-1491: agents bring him calls the truth already settles, or that are another agent's to make. |
| W6 | DYD-1440 `3daad293`, `55927438` | `dydo/core.md` is "Temporary"; its index line: "Drop it". |
| W7 | DYD-1440 `33cb7cce` | The ticket-captain skill "tastes" good; "We probably need to perfect it and change a few things". |
| W8 | DYD-1372 `051616a1` item 1 | A core he approves, then a process for the rest: "if the core is correct then I can have confidence that the rest is correct as well." |
| W9 | DYD-1372 `051616a1` item 2 | "A blocker is a problem that's so bad that it needs fixing now. A should is a problem which needs a fix, but the fix can wait [...] And a nit is an observation which will be ruled on, it may not need a fix at all." |
| W10 | DYD-1372 `051616a1` item 3 | Stale records are weeds and get pulled. |
| W11 | DYD-1372 `051616a1` item 4 | Order of truth: the spec is closest, the grilling transcripts hold his words, "if those conflict the latest ones are correct", then the DRs, the Axioms and Principles; "my word is recorded as well." |
| W12 | DYD-1372 `051616a1` item 5 | "Mechanical" means easy to follow, hard to mess up, self-healing; "ideally each agent gets the kind of skills and context that they need"; the statechart "can be used to check exactly who sees what." |
| W13 | DYD-1372 `051616a1` item 6 | "the recipe should probably be a process". |
| W14 | DYD-1372 `051616a1` item 7 | A fresh coordinator. |
| W15 | DYD-1372 `dc0952ba` item 1 | The built prose is rejected. |
| W16 | DYD-1372 `dc0952ba` item 2, and the HOLD `2cf052ae` | "Things should be simple enough that we don't need the generator". |
| W17 | DYD-1372 `dc0952ba` item 3 | "I like the statechart, that's useful. It shows the whole process together and that's the test to make sure that the pieces do fit together when measured against it." |
| W18 | DYD-1372 `dc0952ba` item 4 | "I want every dead thing removed"; a crew's skill is its handoff plus what it is given. |
| W19 | DYD-1372 `dc0952ba` item 5 | Bake in what is unique, point at a skill when shared. |
| W20 | DYD-1372 `dc0952ba` item 6 | "when dispatching another agent agents should include a bunch of skills in the dispatch". |
| W21 | DYD-1372 `dc0952ba` items 7 to 9 | A recipe is needed; the repo is restructured last; the `implement.md` draft's taste. |
| W22 | DYD-1372 `aa5b445e` items 1, 2 | "Accepted with changes"; "Okay" to the brief's other recommendations. |
| W23 | DYD-1372 `aa5b445e` items 6, 7 | The dispatch part repeats at least two anchor words of `AGENTS.md`; a leaf's emphasis is on its kind part. |
| W24 | DYD-1372 `aa5b445e` items 3, 4 | A review has a captain; a seat from another family "get[s] their own tickets. Yes, they're leafs." "They're not meant do delegate into further sub agents for sure." |
| W25 | DYD-1372 `aa5b445e` item 5 | "So keeping the escape hatch is probably right." |
| W26 | DYD-1372 `07c86aad`, flavours | Each kind resource says which spine phases its holder uses and skips. |
| W27 | DYD-1372 `07c86aad`, "Fits you" | "if the agent.md says that then the two together are okay." |
| W28 | DYD-1372 `07c86aad`, wayfinding | "This is a very important part. Finding the way towards the spec, one manageable part at a time." "these human points in the workflow have to be timed very cleverly." |
| W29 | DYD-1372 `07c86aad`, roster | "I will write it. (not now). Just use a placeholder for now." |
| W30 | DYD-1372 `07c86aad`, review captain | A review "is also possible to be owned by a captain [...] it will fill the two seats prefering a different model family to the one who wrote the code", with parallel review kinds. |
| W31 | DYD-1372 `07c86aad`, open points | More gaps exist; how a need reaches him is open there (settled later by H16). |
| W32 | DYD-1372 `07c86aad`, item 4 | "4. Lgtm": one Fix ticket lists all its blockers, a sub-ticket only for a big one. |
| W33 | DYD-1372 `777d396e` | "What happens when there is no more ticket? How does the captain know to wayfind?" "Reviewing the reviews is probably not a good idea." |
| W34 | DYD-1633 `59bd7159` (DECIDED, 2026-12-02) | "I like option D": the round after a fix judges the fix's own diff with every lens of its scope, and for each blocker checks every other place in the head where the same problem can occur. It keeps the scope and level of the review it follows; Feature / Milestone and Inquisition keep whole-head reviews. |
| W35 | DYD-1621 `5b1601a4` (DECIDED, 2026-12-02) | A sub-review hands back findings only. Only the review's root captain gives the verdict, rules on nits and files the Bugs; a sub-review captain that splits again pools its children's findings and passes them up. How a review splits, "by slice, by lens, or not at all", is the captain's call: "This is the kind of thing that we should leave to the captain to decide." |
| W36 | DYD-1621 `95b158f7` (DECIDED, 2026-12-02) | "the blocker is basically a bug. There are three types of bugs. Blocker, Should, Nit." A review's blocker is a Bug with Severity `blocker`, a sub-ticket of the work ticket it was found in; on a FAIL the work ticket goes back to In Progress, each blocker Bug goes In Progress, is fixed and closes Done. "the review ticket doesn't get reopened, unlike the W one": each round is a new Review ticket. "what is a fix ticket? It's a bug ticket being in-progress". No Fix ticket. |
| W37 | DYD-1621 `f4b202a1` (DECIDED, 2026-12-02) | The hop types (Implement, Review as a hop, Fix, Blocker, Merge as a hop) go: "these hop types should be eradicated, because they're a source of confusion big time." A part of a ticket carries its parent's Type. "I really like this result centeredness, it works": a captain works from the result it hands back. |
| W38 | DYD-1621 `03f160eb`, `d3044ad7`, with `db0aaae8` (DECIDED, 2026-12-02) | Merge is not a ticket type: "the thing is considered done when it is merged". A change is Done only when it is merged. A merge conflict is resolved by the change's own captain; the resolution gets a Leaf evidence check, or a Ticket review for harmony when the merge is big (the blessed second Merge draft, from `3a585f71`: "It should only be evidence checked most of the time"). A conflict too big for that captain is cut as a sub-ticket of the change, carrying its parent's Type. |
| W39 | DYD-1621 `03008808`, `0e893516` (DECIDED, 2026-12-02) | "Inquisition is a super-review": Review is a Type, and an inquisition is a Review at its biggest scope, its sub-tickets Reviews. Every Review carries exactly one Scope label: Leaf evidence check, Ticket review, Feature / Milestone or Inquisition. A lens is what a scope switches on; it gets no label. |
| W40 | DYD-1621 `835959ac`, `db0aaae8`, `7ddd4971`, `8b8bb8c1`, `5b1601a4` (DECIDED, 2026-12-02) | Process versus craft: process, anything that matters only because a ticket exists, lives in `ticket-captain` and its resources, Brief, Cut, Wait, Ask, Merge, Change, Verdict and Answer, with Findings for a sub-review's captain. Craft lives in skills: `/implement` (its flavours Feature, Bug and Conflict), `/review`, `/research`; Prototype stays its own skill and Type. Every ticket holder is a captain and wears both hats; native helpers get the craft skills. |
| W41 | DYD-1621 `f3449013` (his words, 2026-12-02) | "the wayfinding itself is outsourced to a highly intelligent agent whose job is to find out what's next. And the coordinator just orchestrates these tickets and makes sure that they move forward. And if there is a call to be made, then there is a ticket about that as well. And it's not the coordinator who makes the call." |
| W42 | DYD-1621 `a2a1f47d` (DECIDED, 2026-12-02), keeping his 2026-12-01 ruling on DYD-1619 | "let's keep yesterdays ruling": the writer prepares and the officer presses the button. The writer makes its change mergeable (up to date with the target, conflicts resolved, gates run, PR opened) and hands it back In Review. The officer opens the Review beside the work, not under it, and on a PASS runs `dydo merge` and watches CI. A merge that no longer goes clean goes back to the writer, and the new head gets a fresh review. Merge is the officer's resource. |
| W43 | DYD-1621 `bc27c6ec` (DECIDED, 2026-12-02), and DYD-1649 | The council is a skill, `/council`, with one resource per job (decide, prepare a call for Balazs, judge a disputed ruling, score); a mode of operation, not a ticket type. Its judges are fresh agents from different families with no tickets; the convening captain owns the result. |
| W44 | DYD-1657 `ae49b446` ("Chart wording: Balazs's ruling", HITL, 2026-12-02) | "These look good to me" and "Yes, go ahead": nine new labels for the chart words DYD-1621's rulings made untrue, accepted as shown with no edits (FR8, FR9, FR15, FR16, FR17, FR20, FR21, FR23 and the Fixing, Merging and Done states). The Done state no longer says "Done", because a handed-back change stays open until it merges, and he kept it. The two Done arrows join two cases with "or", as he accepted them. Applied at DYD-1721. |
| W45 | DYD-1719 description (2026-12-02) | On DYD-1657's nine chart mismatches: "I'm not sure why I'm needing to make this call. Like, it's not really domain modeling. If you're only deciding on these arrows, how they are called, I'm not really understanding what I can actually contribute." He approved loosening the rule: where a ruling he has already recorded makes the chart's words untrue, the agent changing the model changes only those words, re-pins them in `check-chart.mjs` and lists each old → new wording in the PR body, and he is not asked first. New wording no ruling covers (a new state, a new arrow, or a word whose meaning changes beyond the ruling) still goes to him. His words are never polished. |

**The grilling transcripts** (Linear documents 3.7.0 grillings A to F and 4.0.0 grilling G). The spec was built from them and cites them rule by rule. They were read again at DYD-1504 for orders the spec does not carry; these are what that found:

| Key | Where | The grilling's record |
|---|---|---|
| G1 | B4a | "Ticket captain (orders the scout pass, answers or escalates its Questions, refines the spec)" |
| G2 | B6 | Whether to widen the seats for a security blocker is the officer's call. |
| G3 | B8a | Read-only helpers use the host's read-only type, or a "don't edit" brief. |
| G4 | C2 | "Nobody judges their own step" is checkable from the record. |
| G5 | C3 | "The next Review waits on every Fix ticket of the round" |
| G6 | C3 | On a re-plan the parent stays In Progress and the re-cut appears as new sub-tickets. |
| G7 | C3 | Nits are read once per Project, at the final inquisition and the landing. |
| G8 | C5 | "captain (closes it after the click, verifying the merge on main)"; the chief of staff flags a HITL Merge waiting too long. |
| G9 | D9 | "during the charting and wayfinding issues should surface before implementation" |
| G10 | D9, D12 | An obvious, reversible call: the officer decides it and records it. |
| G11 | D10 | A captain's own small change is a leaf step with no Implement hop under it. |
| G12 | D16 | "Revert applies to two-way changes only (B8, C6). A one-way PR carries a recovery plan in its body, because reverting the commit does not undo its effect." |
| G13 | D16 | Judging doubtful one-way cases is "proposed for the council". |
| G14 | E1 | The Guard hardening Project runs one lane per family, in series within a family, Urgent first. |
| G15 | E4 | A CI finding about a feature whose ticket is open goes to that ticket's officer, as a lane inside it. |
| G16 | E5 | The push/branch family's captain takes PR 328's branch as its base. |
| G17 | F10 | Weeds are fixed at the lowest level that holds them first; a principle that cites no axiom is rejected. |
| G18 | A, D8 | An edge case is saved, resumed, then resolved silently or bubbled up the chain. |
