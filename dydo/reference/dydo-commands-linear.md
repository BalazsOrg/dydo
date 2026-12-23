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

A Project opens on its top-level tickets: every card with children starts collapsed, on every
visit and on every switch of Project or team. The URL holds the view: besides `team`, `project`
and `focus`, it names each expanded card as one `expanded=<issueId>` parameter. Expanding or
collapsing a card, or pressing Expand all or Collapse all, rewrites the URL in place, so a reload
or a shared link opens the same cards expanded. An id in the URL that is not a card with children
on the map is ignored. When the `focus` of a visit, such as an external blocker's jump, sits inside
collapsed cards, its map opens those cards once, adds them to the URL and centres the focused card.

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

Print a read-only digest or board for one Linear Project.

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

`dydo survey board <project>` groups open tickets by parent, blocking links and active Reviews.
Groups appear oldest first. Each row gives the state, labels, age in whole days, recorded holder
and any running parts or Reviews. On a started ticket, the board shows the latest recorded T3
thread link from a `T3 · <role> · <model>` attachment or a one-line top-level comment.
A dash means there is no unique link to show. The board cannot verify who still holds the ticket.
Treat the output as private because it can contain those links. The board follows additional
pages of labels, attachments and comments. The read fails before printing the board if labels
or pagination metadata are incomplete or a continuation cursor is missing or repeated.

The board considers work related to or blocking a Review, including closed tickets and
links outside the Project. It reads parent labels even when the parent has closed and has no
row. A Review under another Review contributes findings only. A running root Review appears
under `now` while the last completed result remains visible.

The newest completed round by creation time determines the verdict. The Review must be a
linked sibling of the work. With no ticket key in the title, exactly one linked work ticket
must qualify. With keys, the title must start with the subject key or with `Review` followed
by the key. After `Review` the board accepts an optional round (`r6` or `round 6`) and an
optional separator (`of`, `for`, a colon, a middle dot or a dash). Matching ignores case.
Only one linked work key may appear in the title. For example, `Review r6: DYD-1` identifies
DYD-1. A later phrase such as `following review for DYD-10` cannot select DYD-10.
If the evidence disagrees, the board shows `unknown` for the linked work and any directly
named subject. Missing links, placement under the wrong parent, ambiguous matches and ties
between the newest rounds also give `unknown` in place of an older verdict.

Only the root Review captain gives a [verdict](./linear-workspace-standard.md#communication-and-evidence).
Exactly one top-level comment must declare a verdict. Replies do not count. A declaration
starts with `PASS` or `FAIL`, optionally preceded by `Verdict:`, on a heading or ordinary line.
The word must end the line or be followed by a dash, middle dot, colon, comma or period.
Only headings and scope lines may precede the declaration. The Review's scope must appear
once, as a field in the declaration (for example `## FAIL · Ticket review`) or on its own
line, optionally prefixed with `Scope:`. A mention in discussion cannot establish scope.

The board reads each Markdown heading as one unit. In a heading underlined with
`---` or `===` (Setext), line breaks become spaces. A wrapped `Ticket review` can
therefore name the scope. A heading that reads `Previous round Ticket review` cannot.
Likewise, `Notes from earlier Blockers` ends the previous section without opening a
`Blockers` section. Emphasis and link labels follow the same rule.

The board matches the text Markdown displays. It decodes character references once,
so `Block&#101;rs` reads as `Blockers` and `Block&#120;ers` reads as `Blockxers`.
Heading markers, list markers and emphasis delimiters are part of Markdown structure.
Visible punctuation stays in the text. For example, `**FAIL**` declares a verdict,
while `\# FAIL` and `\*\*FAIL\*\*` do not.

A PASS needs exactly one ordinary line outside headings and list items in this form,
using `code`, `docs` or `merge` and two full 40-digit hexadecimal SHAs.

```text
PASS - rubric/type: code; candidate <head SHA>; base <base SHA>
```

This line can declare PASS itself. In that case it starts the verdict body. When it
follows a PASS declaration, it supplies only the candidate and base. It leaves the
current section open, so a list under `Blockers` still counts and entries under
`Shoulds` or `Nits` remain outside the blocker findings.

Any further declaration, repeated scope or extra standalone signature gives `unknown`,
even if the verdicts agree. A second comment declaring a verdict also makes the result
unknown, even when that record lacks evidence. The board reads ordinary prose
and link labels. It ignores quotes, nested lists, code and images, including image descriptions.
List markers alone supply no text. Inline code, images and inline HTML tags keep the
surrounding fragments separate.

A written blocker is required for FAIL and contradicts PASS. Either verdict becomes
`unknown` when the evidence conflicts. The board recognizes two forms.

- A line starting with `Blocker` or `blocker`, separated from the finding by whitespace,
  a colon, a middle dot or a dash, counts in the verdict body or under
  `Findings`, `Review findings`, `Round findings` or `Blockers`. This includes labelled
  opening lines of top-level list items.
- Only under `Blocker` or `Blockers` can an unlabelled finding count. The board checks
  the opening line of each top-level Markdown list item. Another top-level heading ends
  the section, even when empty or containing only code or an image. A heading inside a
  quote or code block leaves the section open.

Only CR, LF and CRLF start another Markdown source line. A form feed, next line
(U+0085), line separator (U+2028) or paragraph separator (U+2029) stays within
the line, as does a character reference for whitespace. In ordinary prose,
`Blocker: Missing&#10;input.` supplies one finding, while
`Notes&#10;Blocker: Missing input.` does not start a labelled finding.

Section labels can stand alone with an optional trailing colon. Findings, Shoulds and Nits
also accept the singular. Shoulds and Nits supply no blockers. A finding must include a
visible letter. After removing the optional blocker label, the board skips the following
forms only when they account for the whole finding.

- A placeholder can be `NA`, `N/A`, `not applicable`, `TBD` or `TODO`.
- An absence statement starts with `none`, `nothing`, or a count such as `no blocking issues`.
  The count uses `no`, `zero` or `0`, optional `blocking`, then `blocker`, `finding` or `issue`
  in the singular or plural.
- An absence statement may add `found`, `identified` or `reported` (optionally preceded by
  `was` or `were`), `to report`, `remain`, `remains` or `remaining`. With or without that
  addition, it may end with `at`, `in` or `for`, then `this scope`, `this round` or `this review`.

Matching ignores case. Whitespace and punctuation may surround the text or separate
the optional additions. The board skips `No blockers found.` and `Nothing to report.`
It counts `No issue key is printed for a completed review.` as a finding. These checks
use fixed wording. Other ways of saying there are no blockers can count as findings.

The final line must identify the holder thread recorded on that Review at verdict time.
The signature occupies an ordinary line. A link in a heading (including one underlined
with `---` or `===`), a list item or its indented continuation cannot sign the verdict.
An unindented signature directly after a list is accepted even without a blank line.
The same forms apply to a one-line holder comment. A thread URL may stand alone, bare or
in angle brackets, with an optional `T3 · <description>` before it. A Markdown link must
occupy the whole line, with a plain label starting with `T3 · ` and no title. The label
can include character references such as `&middot;`. Formatting inside it disqualifies
the signature. Holder links and signatures use the parsed Markdown destination.
It must match the recorded thread and contain no whitespace. For example,
`[T3 · reviewer · model](t3-thread://local/reviewer)`,
`[T3 · reviewer · model](t3-thread&#58;//local/reviewer)` and
`[T3 · reviewer · model](<t3-thread://local/reviewer>)` identify the same destination.
Missing or conflicting evidence gives `unknown`. The board cannot authenticate the
commenter or authorize a merge.

The board also lists open tickets labelled `should` or `nit`, even under closed parents, and GitHub
PRs attached to open work. The [workspace standard](./linear-workspace-standard.md#tickets)
reserves a user's click for one-way changes into master. A PR link alone cannot establish
whether that click is due. The board marks the list unverified and never contacts GitHub.

#### Digest

`dydo survey <project>` reads the Project's non-archived issues, the issues linked from them,
their `blocks` and `related` relations, each issue's priority, and the Project body.

The ledger is the body section under the first `##` heading containing "ledger", in any case, up to
the next `##` heading, read as markdown. Its rows are table rows, with or without edge pipes, and
list items with their continuation lines and the prose under them, quotes included; a nested list
item or table row is a row of its own, and code holds no rows, no identifiers and no headings. A row
names every issue identifier in it, bare or inside a Linear link. Closed means a `completed`, `canceled` or
`duplicate` state; every other state, backlog and triage included, is open.

The survey applies a label filter only to `pickable` and `uncontracted`. It checks the label names
it reads for each issue. At least one must match one of the five Type names `Feature`, `Bug`, `Review`,
`Enablement` or `Prototype`. A `nit` label rules out both findings even if a Type matches.
Both checks ignore case. Neither finding authorizes dispatch.

The first line is `dydo survey <Project name> <UTC ISO time>: <n> findings`. Each finding follows on
its own line, `<kind> <KEY> <title> — <reason>`, sorted by kind and then key:

| Kind | Finding |
|---|---|
| `no-ledger` | The body has no ledger section; its key is `-`. Every open issue is then `unlaned`. |
| `pickable` | An unstarted, unassigned Project issue that passes the label filter, has no open blocker and is not already `unblocked`. |
| `question-no-priority` | An open Project issue labelled `Question` with no priority. |
| `stale-row` | A ledger row whose named issues in the read graph are all closed, unless it is a table row whose `State` cell, the column under a `State` header, is `done` (trimmed, any case, backticks allowed). A list item, or a row of a table with no `State` column, is always stale then. |
| `started-unassigned` | A started Project issue with no assignee. |
| `unblocked` | An open, unassigned issue in the Project or linked from it, with at least one `blocks` relation into it and every blocker closed. For a linked issue, only the blockers in the Project's graph are seen. |
| `uncontracted` | An unassigned Backlog Project issue that passes the label filter and has no open blocker. It is waiting to be contracted to `Todo`. |
| `unlaned` | An open Project issue that no ledger row names, nor its parent's. |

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
reads the same values. One flag ships: `overnight`, `on` or `off`, default `off`. `set` refuses an
unknown flag or value with exit `2` and changes nothing; on success it prints every flag as `show` does.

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
