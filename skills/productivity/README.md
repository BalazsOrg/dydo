# Productivity

24 skills for thinking, writing, and moving work along with the user.

- **animatic** (model-invoked): Make an animatic, a narrated video of still frames. Use when the user asks for an animatic or a narrated explainer, a video for a pull request or a tour of several, or gives feedback on one they have watched.
- **bro** (user-invoked): Stop. That last message did not land: re-pitch it.
- **co-thinker** (model-invoked): An idea not ripe yet. Use when a thought, a doubt or a preference is still open, when a question surfaces that is not yet a ticket, or when a trade-off needs testing before intent hardens into a plan or a Decision Record.
- **council** (model-invoked): Fresh judges from different model families each weigh one question alone, debate it and reach a verdict. Use to decide a call you doubt, prepare a call with trade-offs for the user, judge a disputed ruling, or score and hill-climb what no deterministic check can measure.
- **gg** (user-invoked): Great session: settle this thread if we're done.
- **grill-me** (user-invoked): A relentless interview to sharpen a plan or design.
- **grilling** (model-invoked): Grill the user relentlessly about a plan, decision, or idea. Use when the user wants to stress-test their thinking, or uses any 'grill' trigger phrases.
- **handoff** (model-invoked): Compact the current conversation into a handoff document for another agent to pick up. Load only when the user asks, or when an officer briefs an agent it dispatches.
- **in-your-own-words** (model-invoked): Restate in your own words what you think the user's goals are and what problem they're trying to solve. Load when the user asks, including the user's muster request relayed by the chief of staff.
- **overnight-mode** (model-invoked): Overnight mode, the user away while the chief of staff keeps the night watch. Load only on the chief of staff's muster or morning-brief announcement, or when the user calls overnight mode.
- **papercut** (model-invoked): Report a papercut: something slowed you down, such as a missing lever, misleading output, a guard or harness obstacle, or a wrong or stale instruction. Small ones count.
- **retro** (user-invoked): Conduct a retrospective on a session, reading its papercuts.
- **setup-animatic** (user-invoked): Choose the tools the animatic skill uses in this repo (voice, renderer, style, stitcher), test each one, and record them in dydo/reference/animatic.md. Skip this skill when the configured tools are ready, even for the first animatic. Run it to choose or change tools.
- **show-me** (model-invoked): Help the user understand the current topic visually with concise diagrams, code-shape sketches, and focused HTML artifacts.
- **catch-up** (model-invoked): Catch the user up on the work you hold: each deliverable's purpose, progress, current work and next steps, and what needs him. Load only when the user asks.
- **teach** (model-invoked): Teach the user a new skill or concept, within this workspace. Load only when the user asks.
- **to-ticket** (model-invoked): Break a plan, spec, or this conversation into pickable Linear tickets, tracer-bullet slices wired with native blocking relations. Load only when the user asks.
- **to-project** (model-invoked): Turn this co-think into a Linear Project, with its settled intent and links. Load only when the user asks.
- **to-spec** (user-invoked): Turn the current conversation into a spec and publish it to Linear: no interview, just synthesis of what you've already discussed.
- **update-dydo** (user-invoked): Update this project's dydo to the latest release, keeping every project tweak, and prove the update took effect.
- **walkthrough** (model-invoked): Show me the product as it stands - what changed since the last walkthrough, where to look first, and how to try it. Load only when the user asks, or at the map holder's Milestone or landing step.
- **wayfinder** (model-invoked): Fog in a Project map or inside one ticket. Chart the visible route as Wayfinding Tickets and resolve them one at a time until the destination is reached.
- **writing-for-agents** (model-invoked): Writing documents for agents. Use when creating or editing skills, or modifying AGENTS.md or CLAUDE.md.
- **writing-for-humans** (model-invoked): A passage meant for a person, such as your reply, a question or decision put to the user, or the human part of a PR, ticket or comment. Give the reader all they need to decide, cut AI tells, add voice; a passage meant for agents is writing-for-agents's.
