---
area: project
type: reference
---

# DYD-3489 - Guard-routes L4: the review-block nudge's body file

[DYD-3489](https://linear.app/bodnar-balazs/issue/DYD-3489) is leaf L4 of
[DYD-3320](https://linear.app/bodnar-balazs/issue/DYD-3320). It covers R22-R29 of
[the area record](./dyd-1741-guard-routes-rebuild.md) and follows the method in
[dyd-1734-guard-hook-rebuild.md](./dyd-1734-guard-hook-rebuild.md). Branch `dyd-3320-l4-body-file`,
cut from `dyd-3320-guard-routes` at `6e416394594960c2dee19dd40d2395bfcb69eafd`. This record is
the author's; it claims no independent review.

The spec is the review-block nudge's paragraph in `dydo/understand/guard-system-nudges.md` (gap
G2: guard-shell cut it to this area, and the old `GuardPrReadyTests` carried it). Every expected
value comes from that paragraph's words.

## The class

`DynaDocs.Tests/Integration/GuardRoutes/GuardRoutesBodyFileTests.cs`, a `GuardHookCaseBase`, so
every case gets the scratch homes and has `GH_REPO` and every `GIT_*` cleared. It also pins `SHELL`
to `/bin/bash` and restores it, as L6 does, because a Codex shell call off Windows runs in the
user's `SHELL`.

**Its own checkout.** Every row but the two outside-git rows runs `dydo init`, then
`PushedRepository.Create`, which commits the project on `feature` and pushes it to a local bare
`origin.git`. The body files sit under `dydo/agents/`, which that checkout ignores. Setup asserts
`git status --porcelain` is empty, so the tree is ready. The PR-ready check then passes every call,
and the nudge alone decides the row. No row reaches the network.

**Decoy files.** Every name an expansion, a link or a misread could reach instead also holds a
reviewed body: `reviewed.md$SUFFIX`, `reviewed.md{repo}`, `-`, `~/body.md`, `rev*.md`, `rev?.md`
and `reviewed.md\`. The last three are made off Windows only. So a guard that reads the wrong file
clears the call, and the row goes red.

**Outcomes.** Allowed means the first try passes. Warned means the first try is denied with
`BLOCKED: This PR carries no review block.`, stderr holds no `exception` or `error`, and the
identical retry passes. Refused means both tries are denied with that message. The shell
analyzer's own notices ("contains variable expansion", "embedded newlines") may come before it.

**Lanes:**
- Claude Code's `Bash` and `PowerShell` tools, through the hook `dydo init` installs (`--host claude`);
- the same Bash call with `agent_id`, the worker lane;
- Codex's `Bash` tool with a `turn_id`, its `exec` envelope `["bash","-lc",script]`, and a bare
  `local_shell` argv.

On Windows Codex reads PowerShell, so the Codex Bash lane's bash-only rows are built off Windows
only (`BashReadLanes`).

## Rows

| Behaviour | Method | Rows | What the rows pin |
|---|---|---|---|
| R22 | `ReviewBlockNudge_SeesGhPrCreateBehindTheSpecPrefixesOnly` | 58 | Warned, in Bash, the worker lane and Codex Bash: `gh pr create`, the same after `FOO=1`, `TOKEN=$(…)`, `TITLE=a\ b`, a bare `env`, `env -i`, `-u`, `--unset`, `-C`, `--chdir`, `--`, `env FOO=1`, a chain of those, and after `git status &&`. The PowerShell tool, the exec envelope and argv also warn. Allowed: `gh pr new`, `env -a name`, `/usr/bin/env` and `sudo env`. |
| R23 | `BodyFile_IsReadAsThatCallsBody` | 65 | A reviewed `--body-file`, `--body-file=`, `-F` or `-F<file>` passes; a plain one warns, in all six lanes. The last body file wins, as gh takes it. Two calls on one line warn whatever their files hold, so one call's file never clears another. An inline review still clears by the command text. |
| R24 | `Operand_IsReadOnlyWhenWrittenPlainly` | 77 | Read: bare, single- or double-quoted, a quoted space, `+ _ -`. Warned: partial quoting, a placeholder `{repo}`, `.`, `..`, `//`, a trailing `/` or `/.`, a CR, a no-break space before or after the operand. In bash any backslash warns. |
| R25 | `BodyFile_IsReadOnlyForALoneCall` | 89 | Leading and trailing blanks and a final line break pass. Warned: `dydo pr-ready … && gh pr create … -F f`, `2>&1 \| cat`, `;`, a line break after, `&&`, `\|\|`, `&`, a pipe, a subshell and a group (each holding a second command), a comment, `FOO=1`, `env`, `env -i`, every redirection after or mid-line (`2>&1`, `<`, `>`, `<<<`), and a heredoc. PowerShell: `;`, `*>`, `2>&1`, a line break. |
| R25 | `AbsoluteBodyFile_IsReadOnlyForALoneCall` | 8 | An absolute file is read for a lone call, quoted or bare, in Bash, the worker lane and PowerShell. It warns after `git status &&`, after `printf … > file &&`, and after `;`. A temp folder whose path is not plain (a drive in bash, a `"`) expects the warning, as the spec says of such a path. |
| R26 | `AnExpandingWord_KeepsTheWarning` | 88 | Bash warns on: `$VAR`, `${…}`, `"$@"`, `"${A[@]}"`, `$'…'`, a backtick, `$(…)`, `?`, `*`, `[…]`, a brace list, `~`, a backslash, and `$`, `$(` or a backtick inside double quotes, in the operand or anywhere in the line. Single-quoted text and quoted globs pass. PowerShell warns on: `$x`, `@x`, a method call, `(…)`, `{…}`, a comma, `--%`, a backtick, and `$`, `@` or a backtick in double quotes. Quoted commas, parentheses, braces and `%` pass. |
| R27 | `BodyFile_MustBeAReadableFileInTheCallDirectorysTree` | 21 | Read: in the tree; relative to the tool's `cwd`, also from the worker lane; through a file, directory or absolute link in the tree; at exactly 256 KiB; multibyte UTF-8; with `GIT_DIR` and `GIT_WORK_TREE` exported to a foreign checkout. Warned: 1 byte over the cap, invalid UTF-8, off-limits, a link to an off-limits file, an off-limits name linked to a readable file, a link loop, a link through `..`, `.` or an empty name, a file in a nested repository, a file in `.git`, and an outside file under the exported `GIT_*`. Every row asserts the file's bytes and write time are unchanged. |
| R28 | `AnyOtherBodyFile_KeepsTheWarning` | 19 | Missing, a directory, `-`, `$(…)`, `$VAR`, `~`, outside (absolute and relative), linked out, a directory linked out, over size, and outside git. Each keeps the warning with no error, in Bash and the worker lane. |
| R29 | `DydoJsonCopy_IsReadWithTheCurrentPattern` | 18 | A copy holding the older pattern reads a reviewed body file and warns `FOO=1` and `env -i` calls, also from the worker lane. At block severity it refuses a plain body and still passes a reviewed one. With both copies, the stricter stays, in either order; a notice beside a warn leaves the warn. A custom pattern that is no copy never reads the file. |

**Total:** 443 rows in 9 methods, each with one `Job` tag. A class run takes 61 to 87 s on this
machine. The full suite on `120b9a682`: 4,355 passed, 39 skipped, 0 failed, in 7 min 24 s.

`GuardHookNudgeTests.ReviewBlock_WarnsAPullRequestWithoutAnIndependentReview` (DYD-1734) is not
repeated. Its Bash `--body-file` pair has no row here; the other lanes and flag forms do.

## Traps ported and dropped

The trap pass read `GuardPrReadyTests.cs` at `1fed74fae` in full, and grepped the other seven wiped
files for `pr create`, `body-file` and the review block. Only `GuardPrReadyTests` held rows in this
scope.

**Ported as boundary rows.** DYD-639 and DYD-736 are bugs, named as `trap:` in the Jobs of
R22-R29's methods. DYD-731 is a ruling, cited as the contract of R25's Job.
- **DYD-639:**
  - the `BodyFileCalls` table: flag forms, quoting, chained and prefixed calls, expansions,
    redirections and the `dydo pr-ready … &&` chain;
  - the "may not follow" rows: outside, in-tree file and directory links out, over the cap,
    outside git, exported `GIT_DIR`;
  - the bytes-and-links rows: invalid UTF-8, the cap and one byte past it, UTF-8, off-limits, an
    in-tree link, a link to an off-limits file, a loop, links through `.` and `..`;
  - the absolute-path and Codex argv rows.
- **DYD-639 R3-S1:** the placeholder operand `{repo}`.
- **DYD-731 Option A:** a prefixed lone call's file is not read.
- **DYD-736:**
  - the `dydo.json` copies, current and older;
  - Round 1 N1, a blocking older copy beside the current one.

**Dropped:**
- **The `cli` (`--command`) lane rows.** That lane is DYD-3321's.
- **The empty body file.** An empty file holds no review, so it warns whatever the guard does; no
  plant can tell.
- **The `cd sub && …`, `pushd`, `source env.sh`, `. ./env.sh`, `${ cd sub; }`,
  `git switch|checkout|stash pop && …` rows.** Each is a joined command, the same rule as
  `git status && …`. P10a planted that rule.
- **The PowerShell and `cli` readings of `"…\`printf\`"`.** A PowerShell read that cannot finish
  is refused (R06, L1's). The bash backtick is kept.
- **The Windows-only `:repo` placeholder file.** No Windows plants.
- **`env -S '…' gh pr create`.** In a git tree the PR-ready check refuses it as a wrapper (R05,
  L1's) before any nudge runs, so it has no nudge row.

## Plants

The driver and plant list are kept out of the repo, in `/var/tmp/dyd3489-plants/`. For each plant
it applies exact source edits and runs the class through `run_tests.py` under the 8G cap. It
records the red rows and any build error (`error [A-Z]+\d+`), and restores the bytes. The worktree
was clean after every pass.

One first-round plant failed to build: P55 orphaned `IsPowerShell` (IDE0051). It was rewritten to
keep the member referenced, and rerun. P32's first form kept `at < words.Count` against the
shortened list, so it never read the file; the fixed form reads it.

| # | Bug planted | Red | Methods red |
|---|---|---|---|
| P01 | the nudge fires on `gh pr new` | 3 | R22 |
| P02 | leading assignments are not skipped | 20 | R22, R25, R29 |
| P03 | a bare `env` is not skipped | 35 | R22, R25, R29 |
| P04 | `--unset`/`--chdir` take no value | 6 | R22 |
| P05 | `-C` takes no value | 3 | R22 |
| P06 | `sudo` and `/usr/bin/` prefixes are seen | 6 | R22 |
| P07 | `env -a`'s value is skipped | 3 | R22 |
| P08 | the body file is never read | 79 | R23-R27, R29 |
| P09 | the first body file wins | 12 | R23 |
| P10a | the lone-call rule is dropped | 109 | R25, R26 |
| P10b | P10a, and one call's file clears every call | 118 | R23, R25, R26 |
| P11 | text after the last word is not checked | 3 | R25 |
| P12 | a redirection does not stop the read | 11 | R25 |
| P15 | no word is checked for expansion | 42 | R26 |
| P16 | single-quoted text is not masked | 4 | R26 |
| P17 | bash `~` does not expand | 3 | R26 |
| P18 | bash globs do not expand | 9 | R26 |
| P20 | an unquoted backslash is no expansion | 3 | R26 |
| P21 | bash `$` in double quotes does not expand | 9 | R26 |
| P23 | PowerShell `@` is no splat | 1 | R26 |
| P25 | PowerShell comma and `%` do not expand | 2 | R26 |
| P26 | PowerShell `$` in double quotes does not expand | 1 | R26 |
| P27 | bash: braces and `\` are plain characters | 6 | R24 |
| P28 | PowerShell: braces are plain characters | 1 | R24 |
| P29 | a partly quoted operand is plain | 8 | R24 |
| P30 | the operand need not follow a plain blank | 4 | R24 |
| P31 | the operand need not precede a plain blank | 4 | R24 |
| P32 | a prefixed lone call's file is read | 9 | R25 |
| P33 | a `.` name is allowed | 9 | R24, R27 |
| P34 | a `..` name is allowed | 9 | R24, R27 |
| P35 | an empty name is allowed | 9 | R24, R27 |
| P36 | `-` names a file | 2 | R28 |
| P37 | links on the path are not resolved | 6 | R27, R28 |
| P38 | a link target's names are not checked | 3 | R27 |
| P39 | a file outside the call directory's tree is read | 8 | R27, R28 |
| P40 | a call directory outside git reads its file | 2 | R28 |
| P41 | git honours an exported `GIT_DIR`/`GIT_WORK_TREE` | 1 | R27 |
| P42 | the name as written is not checked off-limits | 1 | R27 |
| P43 | the resolved file is not checked off-limits | 1 | R27 |
| P44 | a file at the cap is refused | 1 | R27 |
| P45 | a file 1 byte over the cap is read | 1 | R27 |
| P46 | invalid UTF-8 decodes leniently | 1 | R27 |
| P47 | the guard writes the file's time | 9 | R27 |
| P48 | a relative file is named from the session `cwd` | 2 | R27 |
| P49 | the worker lane's warn check reads no file | 15 | R23-R27 |
| P50 | the worker lane's block check reads no file | 1 | R29 |
| P51 | the block check reads no file | 3 | R29 |
| P52 | an older copy is not refreshed | 9 | R29 |
| P53 | the laxer copy stays | 7 | R29 |
| P54 | a nudge that is no copy reads the file | 1 | R29 |
| P55 | a Codex shell call reads as PowerShell off Windows | 7 | R24, R26 |
| P56 | Claude's PowerShell tool reads as bash | 6 | R26 |

**52 of 57 plants go red.** Five stay green. Each is a check that an earlier check makes
unreachable at the boundary, on every input:
- **P13, the stdin check.** A `<`, mid-line or after, is also a redirection, so P12's check refuses
  it first.
- **P14, the heredoc check.** A heredoc body always stands after the call's last word, so the
  trailing-text check (P11) refuses it first.
- **P19, bash braces.** The reader splits a word at a brace, so `x{y}` and `{a,b}` give no lone call.
- **P22, a bash backtick in double quotes.** The reader records it as a substitution, which
  `BodyFileIn` refuses first.
- **P24, PowerShell groups and blocks.** The PowerShell reader takes `(…)` and `{…}` as a
  subexpression or a block, so there is no lone call.

These are defence in depth: the product keeps each check, and only a plant on two checks at once
shows it.

**Every code path.** A body file reaches the nudge two ways. `HandleBashCommand` calls it from the
top-level lane and from the worker lane (`isWorker`), once for the block nudges and once for the
warns. Every path was planted: the worker lane's warn read (P49) and block read (P50), the block
read in every lane (P51), and the call directory (P48). The Codex and PowerShell dialects were
planted too (P55, P56). Past `PrBodyAt` the read is one path for every lane.

**No plant targets:**
- the "every reading gives the same operand" clause, and PowerShell's `\` and drive letter in an
  operand. A line is read both ways only for an unmarked Bash call on Windows, or for a bash line
  with PowerShell syntax, and that syntax always carries a character R26 refuses first. No Windows
  plants.
- the FIFO and device case (`Length == 0`, never opened). No portable fixture; a planted open
  would hang the row.

## Hermeticity

Each input the body-file read and the nudge use, and how the class controls it:

| Input | Control |
|---|---|
| `GIT_DIR`, `GIT_WORK_TREE`, every `GIT_*` | The base clears them. R27's two `GIT_*` rows set them and restore them in a `finally`. |
| A checkout above the project | Every row but the outside-git pair has its own checkout, which git finds first. |
| A checkout above the temp folder, for the outside-git rows | The body-file read runs git with every `GIT_*` stripped, so `GIT_CEILING_DIRECTORIES` cannot bound it. Those two rows assert that isolated git finds no work tree, and fail loudly, naming the polluted temp folder, otherwise. |
| `HOME`, `XDG_CONFIG_HOME` | Scratch `HOME`; `XDG_CONFIG_HOME` cleared. The `~` rows read the call directory's literal `~` folder, not the home. |
| `GH_REPO` | Cleared by the base. |
| `SHELL` | Pinned to `/bin/bash`, restored at dispose. |
| The off-limits list | The one `dydo init` writes (`**/secrets.json`, `**/secrets/**`). |

**Hostile runs.** These ran on `120b9a682`, with the hostile values reaching the test host
through `.runsettings`:

| Run | Environment | Result |
|---|---|---|
| Rb | `TMPDIR` inside a git checkout with one commit | 443 of 445 passed (before the R23 Bash pair was dropped). The two outside-git rows failed at their precondition: "the temp folder sits inside a git checkout; run the tests with a TMPDIR outside any checkout". |
| Rd | `GH_REPO=hostile-owner/elsewhere`; `GIT_DIR` and `GIT_WORK_TREE` naming a foreign checkout; `HOME` and `XDG_CONFIG_HOME` with `init.defaultBranch`, `commit.gpgsign=true` and a `core.hooksPath` whose hooks fail and leave a marker | 445 passed; no hook marker, the foreign checkout clean. The only write outside the temp folder was Reqnroll's `xdg/Reqnroll/userid`, as in DYD-1734. |

## Findings and notes for L7

- **F1 ([DYD-3498](https://linear.app/bodnar-balazs/issue/DYD-3498), Bug).** The nudge misses a
  `gh pr create` after a line break, or opened by `(` or `{`. `git status` + newline +
  `gh pr create --fill`, `(gh pr create --fill)` and `{ gh pr create --fill; }` pass with no
  warning, in Bash, PowerShell and Codex Bash. The pattern opens with `(?:^|[;&|]\s*)` and has no
  `Multiline`. The spec's lone-call paragraph names those forms as reasons a file is not read, so it
  expects the nudge to see them. Their rows are left out; the Bug lists them for the fix.
- **R22 overlap.** `Setup/DefaultNudgeTrapTests.APrefixedPrCreate_MeetsTheReviewBlockNudge` (setup
  rebuild) pins four prefixed forms as a DYD-736 trap, outside git. R22 here pins the whole prefix
  list in a ready tree. L7 may keep both or cut the setup rows.
- **`ci.yml`.** L7 adds `GuardRoutesBodyFileTests` to `GUARD_CLASSES`. On Windows:
  - the link rows use `File.CreateSymbolicLink`, as the old class did on `guard-windows`, and
    `DirectoryLinks` (a junction);
  - the Codex Bash lane's bash-only rows are not built;
  - the bash absolute-path rows expect the warning, because a drive is not plain in bash.

  The class has not run on Windows.
- **Shared bases.** No change needed.
- **Findings from plants.** None exposed a product bug.

## Refusals

The hook refused five commands, each for its form only, and each message prescribed a route. I
took that route once per refusal:
- **A chained `cd`, three times.** Twice I reran the same reads without the `cd`, by literal path,
  and they read the same logs. The third chained `sed` on the driver's own file, outside the repo;
  I made that edit with the file tool.
- **Variable expansions in the hostile-run loop.** I ran each run on its own with literal paths;
  they ran the same runs.
- **A Python program on stdin, for a temporary debug edit of `PrCallScanner.cs`.** I used the file
  tool once for the same edit. Afterwards `git checkout` restored the file byte for byte, and
  `git status` showed only my test file.
