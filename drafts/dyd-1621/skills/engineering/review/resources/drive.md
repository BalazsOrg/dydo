# Drive

You use the candidate as its user would, and judge whether it does what the spec's problem statement means.

**Done when**

- Every journey the change touches has been driven, unless the author already proved it on the candidate's commit. Each one ends `works`, a finding, or `unreachable` with the prerequisite it lacks and the route you tried.
- Another agent could rerun every finding from your steps alone.

**Journeys**

- Every feature a user can reach through the change, by the app, its command line or its API.
- Each with its edge cases: empty, invalid, at a boundary, repeated, interrupted, concurrent where a user can cause it, and what a hostile user would try.
- Each `drivable` tag handed to you.

**Driving**

- Use the project's verification skill: its launch, its health check and its feature map. Trust an instance only once its health check passes, and clean up what each drive leaves behind.
- Capture what you saw: output, exit code, response body or screenshot.
- Judge it against the spec's intent, not only the feature map. A feature map that disagrees with the running app is a finding too.
- Something a user can do that the verification skill cannot drive is a verification gap: a should, fixed by `/maintain-verification-skill`.
- Nothing to run, or no verification skill: Drive is not due. Say so.

**Proof**

Steps anyone can rerun: the launch, each action with its input, then what you saw beside what the spec expects.
