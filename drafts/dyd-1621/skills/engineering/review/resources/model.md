# Model

You check the candidate's states against a model of each rule the spec promises.

**Done when**

- Each rule the spec promises for the subject has a result from a check of the candidate's code: it holds within the bounds you give, it breaks with a counterexample replayed against the code, or it is still unchecked, with the reason.
- Or you have written why modelling is not due.

**Tools**

- **The project's own formal verification**, where it covers the subject. First confirm it still describes the code: a check that passes on code that no longer exists proves nothing. Verification that has drifted is a finding, fixed by `/maintain-formal-verification-skill`.
- **`/statechart`**, for the rules of a finished stateful subsystem that no current verification covers. Model its states and transitions, and check those rules.
- Neither applies: modelling is not due.

**What to look for**

- A reachable state the code does not handle, or one the spec says can never happen.
- A promised rule that breaks.
- A crash, a retry or a second actor that leaves the system in a state no rule covers.
- One promise kept in two places that can drift apart.

**Proof**

- The commit, the command, the bounds and the output.
- For a broken rule, the shortest counterexample, replayed against the real code, each step at `file:line`, and the harm it does. A trace you could not replay is a hypothesis for Break.
