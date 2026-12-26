# Engineering

21 skills for the craft: diagnosing, shaping, designing and testing code.

- **author-principles** (model-invoked): Write and keep a project's principles skills, tech or product. Use when a grilling, co-think or retro surfaces a value worth keeping, or a principle needs adding, changing or retiring.
- **codebase-design** (model-invoked): Shared vocabulary for designing deep modules. Use when the user wants to design or improve a module's interface, find deepening opportunities, decide where a seam goes, make code more testable or AI-navigable, or when another skill needs the deep-module vocabulary.
- **create-formal-verification-skill** (user-invoked): Generate a project-local skill that formally verifies the code where a bug costs the most and tests reach the least, in any language, with whichever verification tool fits.
- **create-verification-skill** (user-invoked): Generate a project-local verification skill that drives the app the way a user does, through a deterministic control CLI and a feature map.
- **diagnosing-bugs** (model-invoked): Diagnosis loop for hard bugs and performance regressions. Use when the user says "diagnose"/"debug this", or a ticket reports something broken/throwing/failing/slow.
- **dydo-principles** (model-invoked): dydo's product principles, on what gets built and how. Use for a product call, or to check a spec against them. dydo's own: a project never takes it as a skill.
- **domain-modeling** (model-invoked): Build and sharpen a project's domain model. Use when discussing codebase terminology, writing or editing the glossary, or recording or editing a Decision Record.
- **grill-with-docs** (user-invoked): A relentless interview to sharpen a plan or design, which also creates docs (ADR's and glossary) as we go.
- **implement** (model-invoked): Build a change and prove it works. Use for a feature, a bug fix, or a merge conflict.
- **improve-codebase-architecture** (user-invoked): Scan a codebase for deepening opportunities, present them as a visual HTML report, then grill through whichever one you pick.
- **maintain-formal-verification-skill** (model-invoked): Bring a project's formal verification back in line with the code after the code changes. Use when merges, refactors or edits touched verified code without rechecking the model, harness or properties.
- **maintain-verification-skill** (model-invoked): What counts as proof, and keeping a project's verification skill and feature map true to the running app. Use when work must be proved, a drive contradicts the feature map, a touched area has no map file, or a landing wants the whole map audited.
- **pr** (model-invoked): Use when writing a PR body, opening a PR or marking one ready.
- **prototype** (model-invoked): Build a throwaway prototype to answer a design question. Use when the user wants to sanity-check whether a state model or logic feels right, or explore what a UI should look like.
- **research** (model-invoked): Find what is true, cited to its source. Use when a fact or a call waits on what the records, the code, its history or outside sources say.
- **review** (model-invoked): Find what is wrong with a change. Use to read, break, drive or model a candidate.
- **statechart** (model-invoked): A bounded TLA+ model of a stateful design or its code, checked by TLC and drawn as a statechart. Use to catch gaps in a substantial review or optimization of stateful work, or to show the user a checked model's states and shortest bug paths.
- **tdd** (model-invoked): Which tests to write, which earn a place in the suite, and how to prove them. Use when a change needs tests, a bug needs a failing reproduction, a test is up for the suite, or a review reads tests.
- **tech-principles** (model-invoked): The engineering principles every change is built and reviewed against.
- **verify-dydo** (model-invoked): Verify DynaDocs CLI and guard journeys in owned disposable projects, with retained evidence. Use for runtime proof, release inquisition or a mapped regression.
- **wizard** (model-invoked): User-only setup, credentials or cutover steps need a repeatable interactive bash procedure; the Enablement captain uses this method.
