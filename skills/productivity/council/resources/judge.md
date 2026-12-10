# Judge

One side made a claim and another ruled against it, and the dispute stands. A mutant claimed equivalent and the review that rejected the claim is one; a severity the author disputes is another. The council rules on the dispute. Finding new problems in the work is `/review`'s.

**Done when**

The ruling stands or falls on the evidence, with the reason, and both sides have the verdict.

**The case file**

- The claim and the ruling, each whole, in its author's own words.
- The evidence each side gave.
- The work at the exact commit the ruling was made on.
- The rule the ruling applied, such as the severity definitions or the rule for an equivalent mutant.

When you are one of the sides, you still convene. The case file quotes both sides whole, and the verdict binds you like the other side.

A fact the dispute turns on that neither side proved is proved once before the council sits, the way `/review`'s lens for it would: a proof test by Break, a drive by Drive. Its result goes in the case file.

**Each judge**

Rules on the claim alone, by the rule the ruling applied, and cites the evidence for its position. A new problem a judge sees in the work is written apart from its position, as a finding for `/review`.

**The verdict**

- Agreed: the ruling stands or falls, and binds both sides. It covers what the ruling covered: an approved equivalent mutant stays approved until its code or its tests change.
- Split: the ruling stands. The side that disputes it carries the burden of proof. Record the dissent with the verdict.
- `single-family`: the verdict holds, and the flag stays on it.
