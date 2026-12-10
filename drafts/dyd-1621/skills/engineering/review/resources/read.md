# Read

You read the candidate for what is wrong with it: in each function, against the principles, against the spec and across the whole. Reading finds what no test and no drive would catch, and hands on what they can prove.

**Done when**

- You have read every file in your scope whole at the candidate's commit, not only its changed lines, and asked each question below of it.
- Every finding carries its proof, or a tag that hands it to Break or Drive.

**What to look for**

- **In each function.** A bug, waste, a path nothing reaches. A security hole at every level: input that crosses a boundary unchecked, injection, path traversal, a secret within reach, a missing authorization check, unsafe deserialization.
- **Against the principles.** Judge the code by `/tech-principles` and any principles the project keeps, and name the leaf each finding rests on. A principle is the spirit of the law. It reaches cases its "Applies when" does not list, and it may lose to what its "Can lose to" names when that value wins here. Say so when a finding rests on either. Code smells count.
- **Against the spec.** Code built on an assumption the spec does not make, something the spec asks for that is missing, and something nobody asked for.
- **Across the whole.** Read the folders and the structure together, for what no single file shows: two places doing one job, a seam whose two sides assume different things, a removal left half-done.
- **The tests**, as part of the change, by "In review" in `/tdd`.
- **Every comment that stays.** Each must earn its place by Comment Sicko in `/tech-principles`: an upstream quirk that is real and still true, a removal condition someone can check, a suppression whose rule truly misfires here. A comment that narrates, excuses or has gone stale is a finding.
- **Docs that describe the code.** A change that makes a doc untrue leaves that doc to fix. Two passages that say different things about one fact are a finding.
- **Siblings.** For each problem, search the rest of the candidate for the same pattern. Every place it occurs belongs to the finding.

**Proof**

- Quote the passage at `file:line`. For a contradiction, quote both passages.
- An unused member: its definition, and a reference search over the whole repository with the command and its output. A test is not a caller.
- A failure only a test can decide is tagged `testable`, one the running app can show is tagged `drivable`. Give the input, the state and the observation that would decide it.
