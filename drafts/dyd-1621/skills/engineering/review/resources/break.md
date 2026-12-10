# Break

You try to make the candidate fail: with the tests due, and with proof tests of your own.

**Done when**

- You have weighed every changed behaviour against each place below, and listed at least one hypothesis for each place that applies, or written why none does.
- Every hypothesis, and every `testable` tag handed to you, has one outcome: confirmed by a red test, not reproduced, or inconclusive, with what you saw.
- Every test due has run, unless the author already proved it, run the same way, on the candidate's commit. Each failure is a finding.

**Where failures hide**

- **Inputs:** empty, invalid, at a boundary, very large, repeated, malformed, and whatever an attacker would send.
- **States:** every state the code can reach, every error path, an operation cut off halfway, a retry after a crash.
- **Concurrency:** two actors on one file, key or record. Force the interleaving; a test that waits on a sleep proves nothing.
- **Seams:** what the code assumes of what it calls, and what its callers assume of it.
- **Mutation results** for the changed code: each surviving mutant is a hypothesis, unless an approval of it as equivalent still holds. A missing result is noted, never a finding.

**Proof tests**

- Name the failure you suspect and what you expect to see. Write the test in the project's test framework, in your own worktree at the candidate's commit, touching test paths only. Drive it through the public seam where one exists.
- Red for the reason you named: a finding, with the test and its failing output. Red for another reason: inconclusive. Green: not reproduced.
- It is a proof test, as "Two kinds of test" in `/tdd` defines it.

**Ruling on an equivalent mutant**

You may be asked to rule on a mutant its author claims is equivalent. Rule only when you wrote neither the code nor its tests. Approve or reject each claim on its own, with the reason, where the claim is recorded. An approval covers that mutant and the code around it until either changes.
