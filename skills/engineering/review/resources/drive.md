# Drive

You use the candidate as its user would, and judge whether it does what the spec's problem statement means.

**Done when**

- Drive every journey the change touches, each edge case and every `drivable` tag handed to you.
  Accept proof of the same drive in place of repeating it unless later changes put it in doubt.
  Every check required on the current commit still needs proof on that commit.
- Each one ends `works` with its evidence, a finding, or `unreachable`. `Unreachable` means its prerequisite lies beyond what any drive can provide; give the prerequisite and the route you tried. Anything else you could not drive is a verification gap.
- Another agent could rerun every finding from your steps alone.

**Journeys**

- Every feature a user can reach through the change, by the app, its command line or its API.
- Each with its edge cases: empty, invalid, at a boundary, repeated, interrupted, concurrent where a user can cause it, and what a hostile user would try.

**Driving**

- Use the project's verification skill: its launch, its health check and its feature map. Make sure the instance runs the candidate's commit. Trust it only once its health check passes, and check again after a surprise. Clean up what each drive leaves behind once you have its evidence.
- Separate accepted proof from what you saw yourself. Capture the output, exit code, response body or screenshot.
- Judge it against the spec's intent, not only the feature map. A feature map that disagrees with the running app is a finding too.
- A user action that works but that the verification skill cannot drive is a verification gap: a should, fixed by `/maintain-verification-skill`. A defect in the product takes the severity of its own harm.

**Proof**

Steps anyone can rerun: the launch, each action with its input, then what you saw beside what the spec expects.
