# Read

You read the candidate for what is wrong with it: in each function, against the principles, against the spec and across the whole. Reading finds what no test and no drive would catch, and hands on what they can prove.

**Done when**

- You have read every file in your slice whole at the candidate's commit, not only its changed lines, and asked each question below of it.
- Every finding carries its proof, or a tag that says how to decide it.

**What to look for**

- **In each function.** A bug, waste, a path nothing reaches. A security hole at every level: input that crosses a boundary unchecked, injection, path traversal, a secret within reach, a missing authorization check, unsafe deserialization.
- **Against the principles.** Judge the code by `/tech-principles` and any principles the project keeps. Read each leaf you cite in full, and name it on the finding. Apply a principle by its spirit: it reaches cases its trigger does not list, and it can lose to a value that wins here, such as the one its "Can lose to" names where it has that field. Say so when a finding rests on either. Code smells count.
- **Against the spec, the project's recorded decisions and its standards.** An assumption none of them makes, a contradiction with one, something asked for that is missing, and something nobody asked for.
- **Across the whole.** Read the folders and the structure together, for what no single file shows: two places doing one job, a seam whose two sides assume different things, a removal left half-done.
- **The tests**, as part of the change, by "In review" in `/tdd`. A coverage report is information, never a finding.
- **Every comment that stays.** Trace the code it names: it must be true today and earn its place by Comment Sicko in `/tech-principles`. A comment you cannot prove true is a finding. When a comment excuses a workaround, name the symbol that needs reshaping.
- **Docs, help text and messages.** Check each one that describes the changed code against what the code now does. A doc's reason for why the code is so rests on a recorded decision or a principle. Two passages that say different things about one fact are a finding.
- **Exclusions.** An entry added to a check's ignore list, baseline or skip list that covers hand-written code is a finding unless its reason holds.
- **File-token exclusions.** For files nobody writes by hand, check the reason and the exact path or generated-directory glob.
  Authored code needs its own ticket, then a council check, then user approval. A PR cannot grant itself this exception.
- **Siblings.** For each problem, search the whole codebase at the candidate's commit for the same pattern. Every place it occurs belongs to the finding.

**Proof**

- Quote the passage at `file:line`. For a finding against the spec, a decision or another passage, quote both sides.
- An unused member: its definition, and a reference search over the whole repository with the command and its output. A caller in tests alone does not count. Account for published interfaces and code reached by name at runtime.
- What reading cannot decide is tagged `testable`, `drivable` or both, with the input, the state and the observation that would decide it, and the severity it would have if proved. Report it whether or not Break or Drive runs.
