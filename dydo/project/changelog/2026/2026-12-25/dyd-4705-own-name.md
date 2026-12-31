---
area: project
type: changelog
date: 2026-12-25
---

# DYD-4705 - A call that starts with dydo's own name runs nothing

## Summary

`dydo dydo guard lift 5` passed the guard, and the lift then opened, although only the user may run it. The guard
judged the words as they were written, but the program dropped a first word that was its own name, or a path to it,
and ran the rest. The reminder before `dydo mode set` was missed the same way.

`dydo` now refuses such a call: it says that nothing ran and exits `2`. The post-write hook, which reads its words
separately, refuses a second `guard` in the same way. A file or folder called `dydo` anywhere later in the call is
still an ordinary argument, as in `dydo check dydo`.

`dydo dydo statechart resume`, which did nothing and exited `0`, gets the same refusal (DYD-4616), and so does
`dydo dydo code-check` (DYD-4609).

## Files Changed

- `Commands/CliParsing.cs`, and `Commands/GuardCommand.SkillComments.cs`, where the post-write hook gets a command of its own
- `DynaDocs.Tests/EndToEnd/OwnNameProcessTests.cs`, new, and `GuardPostWriteProcessTests.cs` beside it
- `dydo/reference/dydo-commands.md` with its `Scaffold/` copy, `dydo/understand/guard-system-hook.md` and this entry
