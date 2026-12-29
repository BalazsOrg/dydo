---
area: general
type: decision
status: accepted
date: 2026-10-28
applies: [dydo-effort-right-sized-bureaucracy]
---

# 058 - Review Severities: Blocker, Should, Nit

> The [amendment of 2026-12-13](#amendment-2026-12-13---review-rounds-and-findings)
> records who gives the verdict and where findings go. It supersedes the Fix ticket and
> Shoulds batch routes in the DR 070 note below. It also records the narrower rule of 2026-12-22
> for which open shoulds hold the 4.0.0 landing.

> **§1 amended by [070 - Statuses as Sub-tickets, Shoulds and the Map](./070-statuses-as-sub-tickets-shoulds-and-the-map.md)** for where a blocker and a should go, and who registers a should, only: a blocker becomes a Blocker ticket inside the round's Fix ticket, and `Implementing` is deleted (C1, C3); a should is its own ticket under the ticket where it was found, registered by the round's holder, collected later in a Shoulds batch (C9). The severities and the verdict rule stand. The rest remains in force.

> **§1's severity definitions amended** (Balazs, 2026-11-21, [DYD-1372 DECIDED, item 2](https://linear.app/bodnar-balazs/issue/DYD-1372#comment-051616a1-699e-4d8f-89eb-ca67e0509d39)). [DYD-1436](https://linear.app/bodnar-balazs/issue/DYD-1436#comment-8909e635-1fc2-4f2c-8fe9-7bfebec260b0) recorded the definitions of blocker, should and nit on the temporary core page and in DR 058. The old wording, "the intended case is wrong", "a real bug callers will hit, inside the intent" and "everything else", is retired, and so is the list of what is always a nit. Each severity's route and the verdict rule stand. The rest remains in force.

> **§1's nit bullet and the Consequences line on unaddressed nits amended** (Balazs, 2026-11-22, [DYD-1440](https://linear.app/bodnar-balazs/issue/DYD-1440/walkthrough-balazs-reads-the-first-proof-in-full), "Unless it's their job to decide a thing. Because then they decide that."): a reviewer rules each nit, and the final walkthrough lists each that needs no fix with its ruling (one ruled to need a fix becomes a should, listed as one), bringing the user only rulings already made. "The user promotes any" is retired. The rest remains in force.

> **Partially superseded by [059 - Inquisition Rebuilt: Area Map, Three Phases, Rounds Until Clean](./059-inquisition-rebuilt-area-map-three-phases-rounds-until-clean.md)** for §1's *a nit gets no Linear ticket*, in inquisitions only: an inquisition's nits go on its round's nit ticket. The rest remains in force.

> **Partially superseded by [065 - Review Placement and the Merge-Review Cut](./065-review-placement-and-the-merge-review-cut.md)** for §2's *round 1 still seats two reviewers* and *the fifth consecutive FAIL still stops the loop* only: seats scale with the breadth and depth of the work instead of two on every first round, and the fifth-FAIL stop gives way to a checkpoint after round 3. The rest remains in force.

Every review finding carries one of three severities, `blocker`, `should` or `nit`, and only a
blocker makes the verdict FAIL. Should and nit findings are deferred, never dropped. Ruled by Balazs
on 2026-10-27 in [DYD-398](https://linear.app/bodnar-balazs/issue/DYD-398).

## Context

Until now a reviewer had no severity: "a finding is a FAIL - YOU SHALL NOT PASS", the captain
treated every FAIL as binding, and round 1 merged two reviewers' findings. That ratcheted scope:
every nit became a fix hop, and the only brake was the fifth-FAIL stop.

The rule was a reaction to early dydo, where reviewers self-assigned severity, returned "pass with
notes", and the notes were ignored. Balazs's correction (2026-10-27): the old rule was right that
findings must be answered, wrong that every finding must be answered *now*. With agents it is often
better to make progress, let the whole exist, then fix; some problems solve themselves. **The
innovation is deferring fixes, not eliminating them.**

Source: t3dotgg/tstack `sol-loop` and `babysit-pr` (MIT), read 2026-10-27,
<https://github.com/t3dotgg/tstack/blob/main/skills/sol-loop/SKILL.md>. Adopted as an idea; no text
is copied.

## Decision

1. **Three severities, on every rubric** (code, docs, spec, project-plan, merge):
   - **blocker** - as [DYD-1372, item 2](https://linear.app/bodnar-balazs/issue/DYD-1372#comment-051616a1-699e-4d8f-89eb-ca67e0509d39) defines it: a problem so bad
     that it needs fixing now. Only a blocker makes the verdict FAIL and returns the
     ticket to `Implementing`. A merge-review FAIL is a blocker, routed as before.
   - **should** - as [DYD-1372, item 2](https://linear.app/bodnar-balazs/issue/DYD-1372#comment-051616a1-699e-4d8f-89eb-ca67e0509d39) defines it: a problem that needs
     a fix, but the fix can wait. It does not block the ticket. The
     captain, or the map holder for a project-plan review it runs, files it directly as its own
     ticket: Type matching the finding (Bug by default), Mode AFK, `Backlog`, in the source's
     Project, linked to the source ticket and the review block, natively wired as a blocker of the
     Project's landing Merge Ticket when that exists; otherwise the map holder wires it when it
     creates the landing ticket. Outside a Project it is a team ticket in `Backlog` the user sees.
     This is the captain's one exception to taking an adjacent outcome only on the user's word.
   - **nit** - as [DYD-1372, item 2](https://linear.app/bodnar-balazs/issue/DYD-1372#comment-051616a1-699e-4d8f-89eb-ca67e0509d39) defines it: an observation that
     gets a ruling, and may need no fix at all. It is one line on the ticket's record, with
     no Linear ticket; the final walkthrough lists unaddressed nits and the user promotes any.
2. **Verdict.** FAIL iff at least one blocker. A PASS may list its should and nit findings in the
   form's `Deferred` tail; a FAIL finding carries `severity:`. Round 1 still seats two reviewers;
   their findings merge into one deduplicated block, which FAILs iff either found a blocker. The
   fifth consecutive FAIL still stops the loop.
3. **Severity check.** The fix-hop author checks each finding's severity against the source, not
   the reviewer's label, fixes only the blockers, and may disagree with a label with evidence
   (file:line, test, output) in its `IMPLEMENTED` behaviour. The captain records every changed label
   with its reason. A should-ticket's own author may close it with a reason.
4. **Fix hops narrow.** A fix hop prefers the change that deletes or narrows code; review must not
   grow the PR.
5. **Landing.** A Project lands only when every should-ticket is `Done` or closed with a reason;
   the map holder sequences them.

"No PASS with notes" survives in a new sense: there is no unlabelled note. Every finding carries a
severity and is answered - fixed, ticketed, recorded, or relabelled with evidence. Nothing is
silently dropped.

## Amendment 2026-12-13 - review rounds and findings

The individual DYD-1621 decisions of 2026-12-02 take precedence where the routes below
conflict with §§1–5, Consequences, Supersedes or the earlier amendments. The severity
definitions stand. Only a blocker makes a Review FAIL.

**Who decides.** Balázs agreed to the [division of review work](https://linear.app/bodnar-balazs/issue/DYD-1621#comment-5b1601a4-c2fa-40b2-a3fa-830dfcedf21f)
with "(a) looks good." The decision assigns the verdict, each nit ruling and the filing
of Bugs to the root Review captain alone. A sub-review returns findings only. The
"reviewer" who rules on nits in the November 22 amendment is the root captain.
A nit ruled to need a fix becomes a should.

**Where a blocker goes.** On [hop Types](https://linear.app/bodnar-balazs/issue/DYD-1621#comment-f4b202a1-80c6-4fe2-adc9-98587a3e1135),
Balázs said "But then these hop types should be eradicated, because they're a source of confusion big time."
On [a failed review](https://linear.app/bodnar-balazs/issue/DYD-1621#comment-95b158f7-4798-41bf-a2be-7bc42f235b6b)
he said "Because a blocker is basically a bug that's labeled a blocker." He also asked
"And again, what is a fix ticket?" and answered "It's a bug ticket being in-progress, worked on and then done, when it's fixed."

On FAIL the work ticket goes back to `In Progress`. Since 26 December 2026 it never leaves
that status for a Review ([DYD-2862](https://linear.app/bodnar-balazs/issue/DYD-2862)). The root Review captain files each
blocker directly under that work ticket as a `Bug` with Severity `blocker`. This replaces
both the return to `Implementing` and the Blocker ticket inside a round's Fix ticket.
The decisions retire both the Blocker and Fix Types. The Bug goes `In Progress` and
closes `Done` when fixed. The severity check in §3 and the preference for a narrow
fix in §4 still apply on the Bug itself.

**Where the next round goes.** On [who opens the Review](https://linear.app/bodnar-balazs/issue/DYD-1621#comment-a2a1f47d-7d53-4395-93f5-34d2d1dfec56),
Balázs said "let's keep yesterdays ruling". The recorded application gives the writer's
officer that job. The officer opens a fresh `Review` beside the same work ticket for
each round, including the round after the fixes. The previous Review stays closed.
On [retiring the Merge Type](https://linear.app/bodnar-balazs/issue/DYD-1621#comment-03f160eb-f5f2-4f4d-942d-9c011c0219b2),
Balázs said "Drop it then." The decision retires the Merge ticket assumed in §1.
A change reaches `Done` only when merged.

**What can stay open.** On [a should outliving its parent](https://linear.app/bodnar-balazs/issue/DYD-1621#comment-d5a88a46-4614-41e0-afaf-dde9f36ff95a),
Balázs called them "should bugs" and said "a ticket can be complete if it has should subtickets."
In the [landing decision](https://linear.app/bodnar-balazs/issue/DYD-1621#comment-98e82dcd-c49c-429e-8116-d881d03647e8)
he said "We should block a project from landing if it has shoulds. And I like the discoverability part."

The root Review captain files a should as a Bug with Severity `should` under the ticket
where it was found. It stays there even when its parent is `Done`. The decision calls
for it to be discoverable as `pickable` on `dydo survey board`. This replaces moving it
to a Shoulds batch. Under this ruling of 2 December, any open should in the Project
blocks landing, even after its parent closes.

**The 4.0.0 landing, decided on 22 December 2026.** For dydo 4.0.0 only, the
[release cut](https://linear.app/bodnar-balazs/issue/DYD-1076#comment-a61b549f-00e9-4fe3-87fb-dea8feb8870b)
narrows the ruling above. Balázs was asked whether to hold 4.0.0 only for fixes to broken
behaviour, data loss or security holes, and move the rest to 4.0.1. The answer was
"I can get behind this, I want to get 4.0.0 as soon as possible (while still not rushing it too much)".
An open should holds that landing only if it fixes one of those three. Every other should
moves to 4.0.1. The decision covers this landing and sets no rule for later ones.

## Consequences

- A nit no longer costs a fix hop, so review rounds stop ratcheting scope.
- Should-tickets add Backlog tickets to a Project and gate its landing; the map holder sequences
  them like any other work.
- Unaddressed nits reach the user at the final walkthrough rather than vanishing.
- A reviewer's label is a claim, not a ruling: the author can contest it with evidence, and the
  record shows every change.

## Supersedes

Partially supersedes [DR 045](./045-flow-map-hats-review-tiers-and-working-tree-contract.md)'s
"a note is a finding, and a finding is a FAIL" and
[DR 031](./031-sprint-auditor-charter-rewrite.md)'s "no pass with notes", for that question only,
and [DR 047](./047-supersymmetry-hop-statuses-merge-issues-and-the-release-protocol.md)'s "every
review FAIL returns the Issue to `Implementing` whatever it found": a FAIL now means a blocker, and
only blockers go to the fix hop. All three stay `accepted` otherwise.

## Related

- [Work Model](../../understand/work-model.md) - The review block and its severities
- [Glossary](../../reference/dydo-glossary.md) - Severity and Ticket review
- [Linear Workspace Standard](../../reference/linear-workspace-standard.md#communication-and-evidence) - The PASS and FAIL forms
