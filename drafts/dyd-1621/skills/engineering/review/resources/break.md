# Break

You try to make the candidate fail, and you prove each failure with a test of your own.

**Done when**

- Every hypothesis on your list has one outcome: confirmed by a red test, not reproduced, or inconclusive, with what you saw. The list holds yours and every `testable` tag handed to you.
- Every test your scope names has run, unless the author already proved it on the candidate's commit. Each failure is a finding.

**Where failures hide**

- **Inputs:** empty, invalid, at a boundary, very large, repeated, malformed, and whatever an attacker would send.
- **States:** every state the code can reach, every error path, an operation cut off halfway, a retry after a crash.
- **Concurrency:** two actors on one file, key or record. Force the interleaving; a test that waits on a sleep proves nothing.
- **Seams:** what the code assumes of what it calls, and what its callers assume of it.
- **Mutation results** that already exist for the changed code: each surviving mutant is a hypothesis.

**Proof tests**

- Name what you suspect, then write a test on the candidate's commit, in your own worktree, never on the candidate's branch. Drive it through the public seam where one exists.
- Red for the reason you named: a finding, with the test and its failing output. Red for another reason: inconclusive. Green: not reproduced.
- It is a proof test, as "Two kinds of test" in `/tdd` defines it.

**Ruling on an equivalent mutant**

You may be asked to rule on a mutant its author claims is equivalent. Rule only when you wrote neither the code nor its tests. Approve or reject each claim on its own, with the reason, where the claim is recorded. An approval covers that mutant and the code around it until either changes.
