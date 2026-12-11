# Brief

You dispatch another agent onto a ticket. It starts with your brief and the repository's `AGENTS.md`: it has none of your conversation and none of what you read.

**Write the brief**

Open with these three sentences: `You are the captain of <KEY>. Its contract is your outcome. Your officer is the captain of <your ticket's key>.`

Then name:

- `/ticket-captain`, and every other skill the work needs, each with a slash.
- Its level, by "Your level" in the `ticket-captain` skill.
- Its result: a change, a verdict, findings, an answer, a route, or a session with the user.
- How the ticket fits your ticket and the spec.
- The truth documents the project keeps beside the spec, or that there are none.

| Its result | The brief adds |
| --- | --- |
| a change | `/implement` and `/pr`; the branch and base it works on, and the target it makes it mergeable for; the paths it owns; the gates it runs |
| a verdict | `/review`; the candidate, its head and base; the model that wrote it; the ticket judged; the governing spec, or that there is none; the Scope, by [Verdict](verdict.md)'s table; what the author already proved |
| findings | the same as a verdict, and the slice and lenses it takes |
| an answer | `/research`; the question, and the ticket that waits on it |
| a route | `/wayfinder`; the ticket whose route is not in sight, and its spec |

A review's level is its Scope's level or more, and a level-0 review goes to a model family other than the author's.

**Dispatch**

- Send the brief with `delegate_task`. Give the agent its own worktree (`isolation: "worktree"`) when it writes.
- A reviewer never wrote any part of the candidate. Prefer a model family other than the author's.
- Pick the model and its effort by [Roster](roster.md).
