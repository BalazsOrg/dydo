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
- Severity follows the harm the case can do. A real case is anything a user can do, a hostile user included, and anything the world can do to the code: a crash, a retry, a second actor, a failing dependency.
- A case an attacker can reach is never a nit, however unusual the attack. A case no user would hit in practice, and that would do little harm if one did, is a nit.
- A fix you propose is in proportion to the worth of the change. Its cost never lowers the severity.
- Checkable without you: the passage at `file:line`, or the steps you took and what they printed.
- Every blocker you can see, in one pass.

**While you look**

- Judge against the spec's problem and goals, not only the contract. The behaviour the change keeps unchanged is judged against the same goals.
- Accept what the author already proved on the candidate's commit. List it apart from what you saw yourself.
- Change nothing on the candidate's branch.
- Every lens looks for security holes.

**Your lens**

Your review's scope says which lenses are yours and how far each goes. Work each one as far as the scope takes it.

- Reading the code: [Read](resources/read.md).
- Trying to break it: [Break](resources/break.md).
- Using it as its user would: [Drive](resources/drive.md).
- Checking its states against a model: [Model](resources/model.md).

A round after a fix judges the fix's own diff through every lens due, and checks that each blocker of the round before is closed. For each blocker, it searches every other place in the codebase where the same problem can occur.
