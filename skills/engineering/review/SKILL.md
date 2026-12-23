---
name: review
description: Find what is wrong with a change. Use to read, break, drive or model a candidate.
---

# Review

Report every blocker you can see in one pass. Keep looking after the first.

**One severity per finding**

- A **blocker** needs fixing now.
- A **should** needs a fix that can wait. A later refactor may solve it.
- A **nit** may need no fix. A case nobody would hit in practice, with little harm if they did, is a nit.

Judge by the harm. Count crashes, retries, concurrent actors and failing dependencies. A hostile user is a real user. A case an attacker can reach is never a nit.

Keep proposed fixes proportionate. Cost never lowers severity.

Make each finding checkable without you. Quote the passage at `file:line` or give the steps and what you saw.

**While you look**

- Judge the change against the spec's problem and goals. Check for regressions in behaviour it should have left alone.
- Accept the author's proof of a test or journey run the same way on this commit. Rerun an earlier check only if later changes put its result in doubt. Separate accepted proof from what you saw yourself.
- Leave the candidate's branch and product code untouched.
- Every lens looks for security holes.

**Your lens**

Take each lens as far as your scope requires.

- [Read](resources/read.md) the code.
- [Break](resources/break.md) it with tests.
- [Drive](resources/drive.md) it as a user would.
- [Model](resources/model.md) its states and check its promises.
