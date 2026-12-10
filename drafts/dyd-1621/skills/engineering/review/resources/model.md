# Model

You check the candidate's states against a model of each rule the spec promises.

**Done when**

- Each rule the spec promises for the subject is checked: it holds, or it breaks with a counterexample.
- Or you have written why modelling is not due.

**Tools**

- **The project's own formal verification**, where it covers the subject. First confirm it still describes the code: a check that passes on code that no longer exists proves nothing. `/maintain-formal-verification-skill` brings it back in line.
- **`/statechart`**, for a finished subsystem with a state machine and no verification of its own. Model its states and transitions, and check each promised rule.
- Neither applies: modelling is not due.

**What to look for**

- A reachable state the code does not handle, or one the spec says can never happen.
- A promised rule that breaks.
- A crash, a retry or a second actor that leaves the system in a state no rule covers.
- One promise kept in two places that can drift apart.

**Proof**

The shortest counterexample trace, each step mapped to the code at `file:line`.
