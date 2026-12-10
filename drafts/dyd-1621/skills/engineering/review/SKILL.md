---
name: review
description: Find what is wrong with a change. Use to read, break, drive or model a candidate, or to rule on a finding.
---

# Review

You look at a candidate for what is wrong with it. Each problem you find is a finding.

**Every finding**

- One severity:
  - A **blocker** needs fixing now.
  - A **should** needs a fix that can wait.
  - A **nit** is an observation. It may need no fix at all.
- A real case: anything a user can do, a hostile user included. A case an attacker can reach is never a nit. A case no user would hit, that would do little harm if one did, is a nit.
- Checkable without you: the passage at `file:line`, or the steps you took and what they printed.
- Every blocker you can see, in one pass.

**While you look**

- Judge against the spec's problem and goals, not only the contract. The behaviour the change keeps unchanged is judged against the same goals.
- Accept what the author already proved on the candidate's commit. List it apart from what you saw yourself.
- Change nothing on the candidate's branch.

**Your lens**

- Reading the code: [Read](resources/read.md). Judge it against `/tech-principles` and name the leaf each finding rests on. Look for code smells and security vulnerabilities.
- Trying to break it: [Break](resources/break.md). Look for security vulnerabilities too.
- Using it as its user would: [Drive](resources/drive.md).
- Checking its states against a model: [Model](resources/model.md).

A round after a fix judges the fix's diff through every lens its scope switches on, as fully as a first round.
