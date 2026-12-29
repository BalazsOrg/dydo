---
explains: ["Commands/MapCommand.cs", "Services/Map/**", "Commands/SurveyCommand.cs", "Services/Survey/**", "Commands/ModeCommand.cs", "Services/ModeState.cs"]
area: reference
type: reference
---

# CLI Commands: Linear and Mode

[CLI Commands Reference](./dydo-commands.md)

## Linear Commands

### dydo map

Serve a read-only, local browser map of one Linear Project.

```bash
dydo map                  # print the URL and open it in the default browser
dydo map --no-browser     # print the URL only
```

`dydo map` reads a personal Linear API key from `LINEAR_API_KEY`. Without one it prints how to create
a key and exits `2` before any network call. Otherwise it serves `http://localhost:<free port>/`,
prints that URL, opens it unless `--no-browser` is given, and runs until Ctrl+C. The server answers
GET only; the key stays in the dydo process and never reaches the browser.

Create a personal API key in Linear under Settings > Account > Security & access > Personal API keys.
Replace `<your key>` in the commands below with that key.

On **Windows PowerShell**, set it for this session and save it for your Windows account:

```powershell
$env:LINEAR_API_KEY = '<your key>'
[Environment]::SetEnvironmentVariable('LINEAR_API_KEY', $env:LINEAR_API_KEY, 'User')
```

The first line alone is session-only and is lost when the session ends. The second persists across
restarts for future apps. Fully restart existing terminal/editor apps to pick up the saved value;
the current shell can run `dydo map` immediately because of the first line.

On **bash/zsh**, set it for the current session:

```bash
export LINEAR_API_KEY='<your key>'
```

To persist it across restarts, also add that export line to your shell startup file. For Bash, use
`~/.bashrc` and ensure your login startup file (for example, `~/.bash_profile`) sources it. For Zsh,
use `~/.zshrc`, or `$ZDOTDIR/.zshrc` if `ZDOTDIR` is set. New interactive shells will load it; run
`dydo map` from a configured shell. Running `export` alone does not save it for later sessions.

The page reads `GET /api/teams`, `GET /api/projects?team=<teamId>` and `GET /api/graph?project=<projectId>`.
These routes read Linear afresh. Opening a Project also requests `GET /api/saved?project=<projectId>`:
its response is `{ "snapshot": null }` on a miss, or a snapshot with `graph` and UTC `fetchedAt`.
The viewer captures this baseline before starting its fresh request, so a fast fresh response cannot
overwrite the old snapshot before it is read. A miss or lookup failure also starts fresh fetching
immediately. Fresh fetching overlaps saved layout and the viewing window.
The saved canvas stays visible for at least two seconds after layout and initial viewport fitting,
then fresh changes use the normal Refresh animation. Its timestamp identifies saved data. A failed
fetch retains that map and timestamp, warns, and permits Refresh to retry. An unchanged graph settles
quietly; reduced motion keeps the viewing window without motion.

The map shows a Project's open tickets and those completed, canceled or marked duplicate in the last
3 days, the closed ones faded, at every depth. A ticket closed earlier stays, faded, only while a ticket
shown sits under it. Linear filters the read on state and closing time, so older closed tickets are not
paged ([DR 070](../project/decisions/070-statuses-as-sub-tickets-shoulds-and-the-map.md), decision 12).
Of those, only what a ticket shown needs is read: each closed ticket above it, by id, the completed
Reviews that judge it, for the verdict, the number of closed tickets inside it, and the names of its closed blockers. A blocker or related ticket in another Project follows the same
3 days, and a relation is drawn only when both its ends are. Archived tickets are never shown.

**Levels.** A ticket with sub-tickets is a small project with a map of its own. A Project opens on its
top-level tickets; a click on such a ticket, or Enter on its title, opens its map, and so on at any depth. A
line at the top names the way there, with a step back to each map above, and says of the open ticket what its
card says: its status, its bar and the open tickets it waits for. A linked ticket that stands elsewhere is
drawn dashed, with the ticket or the Project it is in; a click goes there. Once closed it is not drawn.

**Expand** on a card shows its sub-tickets in place, as the same drawing inside the big one, one level only: a
sub-ticket with sub-tickets of its own opens its own map instead. Expand all does the same for every card on
the map. No line is drawn between a ticket and what it holds.

**Order.** The same rules lay out every map and the inside of every expanded card. Tickets joined by the links
drawn between them form a group, and in a group a blocker sits left of what it blocks. The one exception is a
blocking loop, such as two cards that block each other: one of its links has to go back to the left. Of two
related tickets the older sits left, unless blocking links put it right. Along the top of each group runs its
longest blocking chain: the chain's cards share one top edge, and no other card of the group rises above them.
The group with the longest chain of all stands above everything else. Below it, left to right is time: a group
is as old as its first ticket and never stands right of a newer one, and the tickets linked to nothing stand
in one block for each day they were opened, four wide, under that day. In a block, what is in progress comes
first, then what is in review, what waits and what is closed. When the row grows too wide, neighbours share a
column, the older on top; past the height of a screen the map only grows to the right. A map too big to read
whole opens at its newest end. The order comes from the links, the statuses and when each ticket was opened,
on every drawing; nothing stores a position. Tickets opened at the same moment go by their Linear id.

A card also says what Linear records of the work on its ticket, by the same rules as the [board](#board), so
the two agree:

- **The bar** of a ticket with sub-tickets says how much inside it is closed, in review, in progress and not
  started, at any depth, with the numbers. It counts the closed tickets the map leaves out too. When all of
  them are closed and the ticket is open, a green `all <n> closed` asks for a look.
- **The status** is Linear's, except that work inside moves it: `In Progress` when anything inside is in
  progress, whatever Linear says of the ticket, and `In Review` when something inside is in review and the
  ticket is neither in progress nor in review itself. Hovering says what Linear has. A closed ticket with open
  work inside keeps its status and is not faded. The map writes nothing to Linear.
- **The `now:` line** names the first started sub-ticket or started Review of the ticket, and how many more
  there are.
- **`PASS` or `FAIL`** is the verdict of its newest completed Review, however old; `review ?` when that is not
  plain.
- **`liveness`** marks a ticket that is quiet by the board's rule, and every card it sits under.
- **`⛓ <KEY>`** is an open blocker in another group: one outside the expanded card that holds the ticket.
  `+<n>` counts the others.
- **`✓ <KEY>`** is a closed blocker of the ticket that is not on this map; one inside the ticket is only in its bar.
- **`<n> shoulds`** counts the Project's open `should` tickets under the card, at any depth.

A card without any of these stays short, and a closed ticket with nothing inside is smaller still. Hovering
names every ticket behind the line, `liveness`, `⛓` and `✓`, and the Review behind the verdict.

The legend in the corner starts folded, and the browser remembers whether it was left open.

The URL holds the view: besides `team`, `project` and `focus`, `at=<issueId>` names the ticket whose map is
open, and each expanded card is one `expanded=<issueId>` parameter. Opening a map adds a step to the browser's
history, so Back returns to the last one. Expanding or collapsing rewrites the URL in place, so a reload or a
shared link opens the same view. An id in the URL that the map does not have is ignored. When the `focus` of a
visit, such as an external blocker's jump, is not on the map the URL names, the map that holds its card opens
instead.

The server stores only the latest successful map for each opened Project under the OS user's local
application data `dydo/map` directory, outside repositories. Opaque endpoint/key partitions isolate
credentials and key rotation; corrupt or inaccessible files are treated as misses. No Linear writes,
polling, history, or prefetching unopened Projects occur. Delete this directory to forget saved maps.
`DYDO_MAP_CACHE_DIR` overrides the cache root for isolated tests.

 The viewer is embedded when `viewer/dist/` was built before dydo; a dydo built
without it serves a page at `/` saying the viewer was not built, and `dydo map --help` says so too.

`DYDO_LINEAR_ENDPOINT` replaces the Linear GraphQL URL. It is a test seam for pointing dydo map at a
fake Linear, not a user setting.

### dydo survey

Print what is free to pick up in one Linear Project, or a board of its open work.

```bash
dydo survey 4e6aa9da-f325-4b53-a318-deba4b1b4d26                          # by Project UUID
dydo survey 25acbbb9a90b                                                  # by slugId
dydo survey https://linear.app/<workspace>/project/<name>-25acbbb9a90b    # by Project URL
dydo survey board 25acbbb9a90b                                            # same Project forms
```

`dydo survey` reads one Project once, with the user's `LINEAR_API_KEY`, and prints plain text. It
writes nothing, keeps nothing, and never polls: the caller decides when to run it
([DR 063](../project/decisions/063-dydo-survey-read-only-lane-digest.md)). Without a key it prints
the same key help as [dydo map](#dydo-map) and exits `2` before any request.

#### Board

`dydo survey board <project>` prints a Project's open tickets. It repeats what Linear records and
proves none of it: who wrote a comment, whether a holder is still at work and whether a PR is safe to
merge all stay unchecked. Linear sends open tickets, tickets closed in the last three days and older completed
Reviews. Closing times tell the board when a parent lost its last open part. The first line is `dydo survey board <Project name> <UTC ISO time>: <n> open`.
A read that fails part way exits `2` and prints no board. Treat the output as private, because it
can hold thread links.

A Project of 350 open tickets and 550 completed Reviews took 39 requests and 10 seconds on 2026-12-23. That is 5% of
the points Linear allows a user in an hour, and every key of that user shares them.

**Findings.** What asks for an officer's look comes first, or `none`. `liveness` and `old-should` are one
line each: the count, the oldest five, and a mark on the row of every ticket they count.

| Kind | Finding |
|---|---|
| `liveness` | A ticket in progress has been quiet for 2 hours without an open Review. A top-level ticket must also have no open part for those 2 hours. Its row says `quiet <time>`. |
| `old-should` | An open should past 7 days old whose parent is Done. `survey.shouldDays` in [dydo.json](./configuration.md#fields) changes the days. Its line in the list of shoulds says `parent Done`. |
| `shared-thread` | One thread link is the newest recorded on two or more open tickets, and none of them is part of another. A link on a ticket no longer in progress may only be history. |
| `spec-left` | The Project's status type is `completed` and a document titled `Spec: …` is still on it. |

Quiet time runs from the last change in the ticket's Linear history, or from its newest `liveness <UTC time>: <outcome>` comment when that
is later ([DR 070](../project/decisions/070-statuses-as-sub-tickets-shoulds-and-the-map.md), decision 14).
Closing a Review restarts the clock for the ticket it judged, even a sub-ticket. Closing a direct child also
restarts its top-level parent's clock, except for a should or nit. No other comment does, nor a reply, unless
Linear records a change with it, such as the link it adds to a ticket the comment names.
Linear does not record whether an agent is at work, so a quiet ticket is one to check, not one that
stopped. In progress means any state of Linear's `started` type. A part is an open sub-ticket or an open Review of the
ticket. A should or a nit is no part, because it waits by design.

**Groups.** A parent and its parts, a blocker and what it blocks, and a ticket and its open Reviews
form one group, the oldest first. A row reads:

```text
  <KEY> <title> | <state> [<labels>] | <age>d | recorded holder: <link> | quiet <time> | now: <KEY> <title> | review: <verdict> <Review KEY> | inside: <n> (<how many are closed, in review, in progress, not started>) | waits for: <KEYs>
```

- `recorded holder` is the newest `t3-thread://` link on a started ticket, from an attachment titled
  `T3 · <role> · <model>` or a top-level comment holding nothing else. `—` means there is no single started holder to show.
  The ticket may have left In Progress or distinct links may tie for newest. Handover prose is history.
  The `shared-thread` check still considers the newest unambiguous record on each open ticket.
- `now` names each started sub-ticket, and each started Review of the ticket.
- `review` is the verdict of the newest completed Review, by creation time. A running round leaves the
  last verdict up.
- `inside` counts the sub-tickets at any depth, as the bar on the [map](#dydo-map) does.
- `waits for` names the open tickets that block it, in the Project or outside.

**Which ticket a Review judged.** Its title decides when it opens with a ticket: `Review DYD-1 …`,
`Review r2: DYD-1 …`. Every ticket from there to the explanation counts, whatever joins them:
`Review DYD-1 with DYD-3: …`, `Review DYD-1–DYD-3`, `Review DYD-1, 2 and 3`. The explanation begins at a
colon, a semicolon, a `·` or a spaced dash, at a word such as `after`, `against` or `without`, or at a word
such as `on` or `for` that points at a ticket (`on DYD-3's branch`). Text in brackets does not count.
Best put a colon after the tickets.

When the title does not open with a ticket, it is the Review's parent, or, with no parent, its only linked
ticket. So a Review that sits beside its ticket names it in its title. A Review under another Review is a
seat of it and gives no verdict.

**What the verdict is.** The board and map read verdicts from top-level comments on the Review.
Start a line with `PASS` or `FAIL`, as in `PASS - rubric/type: …` or `FAIL - 1 blocker`. You can wrap
that whole line in backticks. Headings such as `## FAIL — 1 blocker`, `## Verdict, round 2: FAIL`
and `## Round 1 · PASS with one should` also count. Replies do not count.
The verdict reads `unknown` when no line declares one, when declarations disagree, or when the newest
round fits several tickets. An older verdict never stands in for it.

**Open shoulds and nits.** Each open `should` with its age, even under a closed parent, then each open `nit`.

**Waiting on the user, as recorded in Linear (not verified).** Each open `HITL` ticket with its state and
recorded holder, then each click request an open ticket records for a one-way PR. The request and its end are
top-level comments on the change's ticket that open with one of these lines:

```text
Click requested: <PR URL>
Click withdrawn: <PR URL>
Click landed: <PR URL>
```

The newest line for a PR counts. A record that names no single PR, or two newest records that
disagree, prints as `click unknown`.

#### Digest

`dydo survey <project>` reads the Project's open, non-archived issues with their priority and what blocks them,
and the open, unassigned issues outside it that its issues block. Closed means a `completed`, `canceled` or
`duplicate` state; every other state, backlog and triage included, is open. Linear does the filtering, so old
closed work costs nothing; a closed blocker is looked up by its id.

`FutureFeature` stays out of `unblocked`, `pickable` and `uncontracted` until the user promotes it.
The survey applies a Type filter only to `pickable` and `uncontracted`. It checks the label names
it reads for each issue. At least one must match one of the five Type names `Feature`, `Bug`, `Review`,
`Enablement` or `Prototype`. A `nit` label rules out both findings even if a Type matches, and so does
a ticket labelled both `Review` and `Inquisition` unless its parent is itself a `Review`. This keeps the
Project's Inquisition off the list even under a landing, while its seats stay eligible. `unblocked` still reports either.
These checks ignore case. Neither finding authorizes dispatch.

Above 12 open tickets at the top of the Project, the survey adds one finding after the ticket lines.
It gives the count and asks that only outcomes stay there. A ticket counts if it has no parent in this
Project. A closed parent in this Project still counts as a parent.

The first line is `dydo survey <Project name> <UTC ISO time>: <n> findings`. Each ticket finding follows on
its own line, `<kind> <KEY> <title> — <reason>`, sorted by kind and then key:

| Kind | Finding |
|---|---|
| `pickable` | An unstarted, unassigned Project issue that passes the label filter, has no open blocker and is not already `unblocked`. |
| `question-no-priority` | An open Project issue labelled `Question` with no priority, unless it carries `AFK`. |
| `unblocked` | An open, unassigned issue in the Project, or outside it and blocked from it, with at least one `blocks` relation into it and every blocker closed. For an issue outside, only the blockers in the Project are seen. |
| `uncontracted` | An unassigned Backlog Project issue that passes the label filter and has no open blocker. It is waiting to be contracted to `Todo`. |

A successful read exits `0`, findings or not. An argument that is not one Project UUID, slugId or
Linear Project URL, and an unknown Project, are usage errors with exit `2`; the message names what
Linear lacked. An API or network
failure exits `2` with a message naming it. `DYDO_LINEAR_ENDPOINT` is the same test seam as for
`dydo map`.

---

## Mode Command

### dydo mode

Show or set this machine's mode flags.

```bash
dydo mode show                 # list every flag with its value
dydo mode set overnight on     # set one flag
```

The flags live in one file per user and machine, `dydo/mode.json` under the user's local application
data (`%LOCALAPPDATA%` on Windows, `~/.local/share` on Linux), so every project and agent on the machine
reads the same values. One flag ships: `overnight`, `on` or `off`, default `off` while no store exists.
When the store is there but corrupt or unreadable, `show` prints `overnight: unknown`, names the cause
on stderr and exits `2`; the next `set` replaces it. `set` refuses an unknown flag or value with exit `2`
and changes nothing, and a `set` that cannot write exits `2` and keeps the previous value. On success it
prints every flag as `show` does.

`dydo mode set` from an agent meets a built-in warn nudge that `dydo.json` cannot remove or weaken. The
first try stops with the reminder: run this only if you are the chief of staff readying overnight
mode or ending it; otherwise stop. On every host and direct guard invocation, the same command's
retry passes the warning. Its marker uses the existing command-warn key: pattern hash and full
command with whitespace runs normalized. A different command, including the opposite transition,
gets its own warning. Hard blocks run before warnings and preserve their markers. The guard reads the
command as the shell that runs it would, quotes, escapes, here-strings, heredocs and line
continuations included, and splits it only on separators outside quotes. Claude Code's `Bash` tool runs
bash and its `PowerShell` tool PowerShell; Codex, whose payload carries a `turn_id`, runs PowerShell on
Windows and the user's shell elsewhere. A call whose shell is unknown, such as `Bash` from an unmarked
hook on Windows, and any `cmd /c` string are read both as bash and as PowerShell or cmd would. A dydo call at command
position meets the nudge: past environment assignments and wrappers such as `env -i`, `sudo`, `nohup`,
`xargs` and the `&` call operator, as `dydo` under any path or case (`"C:/Program Files/dydo.exe"`,
`DYDO.EXE`), `dotnet ...dydo.dll` or `dotnet run --` with no `--project` or one naming dydo or DynaDocs. The command string of `cmd /c`,
`pwsh -Command`, `bash -c`, `eval` or `Invoke-Expression` and every `$(...)` or backtick substitution
is read with that shell's rules, and `Start-Process dydo -ArgumentList "mode", "set", ...` counts too,
as does an `@(...)` array or `(...)` group as the argument list. A PowerShell `<# ... #>` block comment is skipped. Arguments
of any other program are text, so a commit message, a PR body or a here-string that mentions
`dydo mode set`, even after a `;` inside the quotes, does not meet it. A command the guard cannot read,
such as one with an unbalanced quote or one piping text into a shell, meets it whenever it contains
dydo, mode and set in that order. The reminder applies equally to Claude, Codex, T3 and unknown
hosts, independent of permission mode or hook marker. It prevents accidents, without authenticating
the chief-of-staff role or proving human approval. After actual execution of either transition,
independently run `dydo mode show` and verify the intended value before announcing activation or
shutdown. A setter exit, intent, warning retry or schedule is insufficient. On failure or mismatched
readback, report the transition incomplete and the observed state; report unknown if unreadable.

---

## Related

- [CLI Commands Reference](./dydo-commands.md)
