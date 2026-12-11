# Findings

You look at a candidate for what is wrong with it. Each problem you find is a finding. Your brief, or your row of the review table, says which kinds of looking are yours. As one seat of a review, your findings are your ticket's result.

**While you look**

- Accept as proof what the author already proved. A test or a journey the author ran the same way on the candidate's commit counts: do not rerun it. Rerun one that ran on an earlier commit only when later changes may have broken it. List what you accepted apart from what you saw yourself.
- Commit nothing to the candidate's branch, and change no product code.

**Every finding**

- Give it one severity:
  - A **blocker** is a problem so bad that it needs fixing now.
  - A **should** is a problem that needs a fix, but the fix waits for its natural time: as the code evolves, or batched with other shoulds a refactor naturally picks up.
  - A **nit** is an observation. It may need no fix at all. A case no real user would hit, and that would do little harm if one did, is a nit; a hostile user is a real user.
- Write it so that it can be checked without you: quote the passage at `file:line`, or give the steps you took and what they printed.
- Report every blocker you can see in one pass. Do not stop at the first.

**Reading** (the three Read columns)

- Local: read each changed file, and each function in it, on its own, for what is plainly wrong: a bug, waste, and at every level a security hole.
- Against the principles: judge the code against `/tech-principles` and name the leaf each finding rests on. Look for code smells.
- Against the spec: read the change beside the spec and the code around it, for anything built on an assumption the spec does not make.
- The whole: read the folders and the structure together, for what no single file shows.
- Read the tests as part of the change, by "In review" in `/tdd`. A coverage report, when one was asked for, is information, never a finding, and no gate reads it.
- In a descriptive doc, one that says what the code does, a reason that links no decision record or principle is a finding. A change to the paths a doc's `explains:` declares means checking that doc (DR 072).
- A new entry in a size limit's ignore file must name an exact path or a generated-directory glob, for a file nobody writes by hand, with a reason. An entry for a hand-written file is a blocker, unless its own ticket carries the council check and the user's blessing (DR 069).

**Ruling on an equivalent mutant**

Your brief may ask you to rule on a mutant its author claims is equivalent. Rule only when you wrote neither the code nor its tests. Rule on each claim on its own, approve or reject, with a reason. Write each ruling and its reason on the ticket that holds the claim, where the mutation work resumes. An approval covers that mutant and the code around it until either changes.

**Trying to break it** (the Run tests and Hypothesis columns)

- Run the tests your row names that no receipt you accepted already covers.
- "Mutation on changed" at a `Ticket review` means reading the mutation results that already exist for the changed code. Queue no mutation run and wait on none; note a missing result on your verdict, never as a blocker.
- At an `Inquisition`, each lens is its own seat. Read takes the three Read columns; Break takes the suite, `--heavy`, mutation, the hypotheses and the formal checks; Drive drives the app.
- Name what you suspect is wrong, then write a test of your own on the candidate's commit, in your own worktree, never in the candidate's. If it fails for the reason you named, put the test and its failing output in the finding.
- Such a test is a proof test, by "Two kinds of test" in `/tdd`.

**Driving** (the Drive column)

- Drive each journey that no receipt you accepted already covers. Use the feature as its user would, with the verification skill your brief names. Say for each journey whether it does what the spec's problem statement intends.
- Write each journey as steps anyone can rerun, with what you saw beside what the spec expects.

**Modelling** (the Formal column)

- Run the subject's own formal verification where the project has built one for it, or else model it with `/statechart` when it is a finished subsystem that has a state machine. For a subject with neither, write that modelling is not due.
- With the skill your brief names, model the subsystem's states and each rule the spec promises. Write each rule that breaks as a finding.
