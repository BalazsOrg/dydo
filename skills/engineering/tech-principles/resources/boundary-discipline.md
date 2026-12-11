---
name: principle-boundary-discipline
description: "Apply when wiring validation, error handling, or framework adapters. Concentrate guards at system boundaries (CLI, config, network, external APIs); trust internal types and keep business logic in pure functions."
disable-model-invocation: true
---

# Boundary Discipline

Validate, narrow types, and handle errors where data crosses a system boundary (CLI args, config files, external APIs, network). Inside, trust the types: no re-validation and no redundant null checks. Handle an error where something can be done about it; otherwise let it rise to the user. Never turn an error into a default. Parse raw data into domain types at the system boundary, and keep transport and framework types out of the public surface. Wrap an external library behind a port you own, with a production adapter and a test adapter; that makes it a real seam, even with one consumer. Business logic lives in pure functions with no framework dependencies. The shell that calls them is thin.

Two tests. Is this data crossing a system boundary right now? If not, the validation is redundant. Can this be a pure function the shell just calls? If yes, extract it.

Where the seam goes and what sits behind it: `/codebase-design`.
