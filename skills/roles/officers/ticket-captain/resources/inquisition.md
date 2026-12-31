# Inquisition

One round is one Review of the integrated feature at a pinned SHA. The root captain conducts it and never hunts for defects or dispatches lens reviewers directly.

## Root captain

1. For a runnable product, check that the project's verification skill is ready. If missing, tell the coordinator to have it built before you start.
2. Draw a fresh feature map from the landing diff and file layout, without looking at the old map. Post it as a table on the Review. Keep slices small, even one file. Give each seam its own slice.
3. Choose providers, models and how many agents to run at once by [Roster](roster.md) and `dydo usage`. Tell the coordinator for the next envoy.
4. Above about ten slices, [cut](cut.md) the map into groups of about ten. Keep the seams between groups yourself. Give each group its own sub-review and captain. Do the same for your seam slices, or for the whole map if it fits one group.
5. Keep every sub-review at `Inquisition` scope. Set levels by [Verdict](verdict.md). Give group captains the map, pin, staffing and the instructions below.

## Group captain

Run slices in parallel. On each slice [brief](brief.md) a separate reviewer per applicable lens in the order below. Put the lens in the sub-review title, never on a label. Pass the slice's register entries and earlier tags with each brief.

1. **Read** against intent, code and records. Tag `testable` and `drivable` findings. For prose alone, stop here. Prove a contradiction by quoting both passages.
2. **Break** changed behaviour. Test your own hypotheses and the `testable` findings. Commit only proof tests on a proof branch.
3. **Drive** the journeys, edge cases and `drivable` findings through the verification skill and API. Give rerunnable steps. Flag a user action the skill cannot drive as a should for `/maintain-verification-skill`.

Give each reviewer this instruction with its lens above.

> Use `/review` on your slice and lens. Return [Findings](findings.md), what you checked and what you could not check, with reasons.

Cover the other due cells of the [Scope row](verdict.md) across the group. Say why each omitted lens does not apply. Pool findings and pass them up as they come in.

## Root captain on each return

- Join duplicate sightings across groups. Push the findings register on the audit branch after each return. Keep one entry per finding with sightings, proof, severity and disposition.
- Route unproved findings through the group to the lens that can prove them. If it already ran, have the group send a follow-up. Take decisions beyond your authority by [Ask](ask.md).
- You alone rule and file. File each blocker and should as a Bug under the ticket judged. Put all nits and your rulings on one nit ticket linked to this round. Nits need no proof.
- For a proved Bug with one obvious small fix inside one slice changing no contract, decision or public interface, have a writer prepare the patch from the pinned SHA on its own branch, red then green. Keep the Bug assigned to you until you attach the patch or explain its absence. Then unassign it. Its captain verifies it and gets it reviewed once in the Bug's own chain.

## Close the round

Have a writer deliver the record through docs review into the feature branch. Never merge audit or proof branches. Keep reproduction refs for open Bugs.

Once all findings are in, give the [verdict](verdict.md). Name every uncovered slice, lens, test and journey and why it was missed. A should alone allows PASS but still holds landing.
After blocker and should fixes, the coordinator opens a fresh Review. Start from zero each time until a round finds no blocker and no should.
