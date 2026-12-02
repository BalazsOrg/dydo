# DYD-1621 drafts: captain resources and craft skills

Working drafts from the DYD-1621 session with Balazs (2026-12-02), committed so they survive the session. They are **not live**: nothing loads these files, and the skills under `skills/` are unchanged. The follow-up tickets move them into place.

Every ruling behind them is recorded verbatim as a DECIDED comment on [DYD-1621](https://linear.app/bodnar-balazs/issue/DYD-1621). Where this file and those comments differ, the comments win.

## Status

Every draft here is **blessed for now, not for 4.0.0 as it is**. Balazs, verbatim: "Yes, let's bless it for now, but I want to return to it when the other stuff matured as well, so this is not yet ready to be in 4.0.0 as is." Each gets a return pass before it ships.

| Draft | Replaces | Who reads it | Open in it |
| --- | --- | --- | --- |
| `ticket-captain/resources/change.md` | `implement.md` (process half) | the captain whose result is a change: the writer | ends with the new `ready <KEY>: <head SHA>`; Wait needs its row |
| `ticket-captain/resources/merge.md` | `merge.md` | the officer: it reviews a ready part beside it and merges | |
| `ticket-captain/resources/verdict.md` | `review.md` | the review's root captain, whose result is the verdict | |
| `ticket-captain/resources/findings.md` | `review-findings.md` (process half) | a sub-review's captain, whose result is findings | |
| `ticket-captain/resources/answer.md` | `research.md` (process half) | the captain of a Question or a Research ticket | |
| `ticket-captain/resources/brief.md` | `brief.md` | every captain that dispatches | |
| `ticket-captain/resources/roster.md` | the roster inside `brief.md` | every captain that picks a model | `{roster_placeholder}` until Balazs writes it; `dydo usage` is DYD-1146, not built yet |
| `ticket-captain/resources/cut.md` | `cut.md` | a captain that splits | |
| `ticket-captain/resources/wait.md` | `wait.md` | a captain whose parts are out | takes filler up to two, from the open shoulds under its own ticket only |
| `ticket-captain/resources/ask.md` | `ask.md` | a captain with a call it may not decide | |
| `ticket-captain/SKILL.md` | `SKILL.md` | every captain | Finish's last line goes to the officer's thread |
| `engineering/implement/` (core, Feature, Bug, Conflict) | `implement.md` (craft half) | any agent building a change, native helpers included | the Code section is a placeholder for the coding-standards follow-up |
| `engineering/review/SKILL.md` | `review-findings.md` (craft half) | any agent reviewing | its lens resources (Read, Break, Drive, Model) are not drafted: today's Findings text, refined later |
| `engineering/research/SKILL.md` | `research.md` (craft half) | any agent researching | |

Not drafted here: the `/review` lens resources and the `/council` skill. Each is its own follow-up.

## The rules the drafts follow

- **Process or craft.** Anything that matters only because a ticket exists goes in `ticket-captain` or one of its resources. The work itself goes in a skill. Resources name skills.
- **One audience per resource**, routed by the result the brief names.
- **No decision record numbers** in a skill or resource; they ship to other projects.
- **Nothing a hook or a check raises on its own.**
- **A skill's core holds only what every flavour needs.** Each flavour is a resource of the same shape: Done when, then Ways to get there.
- **Tools and a definition of done, not a procedure.** What a change owes is empirical proof.
- **No line lowers accountability.**
