---
explains: ["Commands/PrReadyCommand.cs", "Services/PrReadyCheck.cs", "Services/ExplainsCheck.cs", "Commands/MergeCommand.cs", "Services/Merge/**"]
area: reference
type: reference
---

# CLI Commands: PR Readiness and Merge

[CLI Commands Reference](./dydo-commands.md)

### dydo pr-ready

Check that a tree is fit to open or ready a PR from. A PR shows the branch as the remote holds it,
so uncommitted or unpushed work is not in it.

```bash
dydo pr-ready                          # check the current directory's tree
dydo pr-ready <path>                   # check another tree
dydo pr-ready --body dydo/agents/workspace/pr-body-<KEY>.md   # also check a PR body
dydo pr-ready --opening --body <file>  # check a body whose review is still pending
```

`--base <ref>` selects the merge target for warnings about changed `explains:` paths
whose explanatory doc was not updated, and for the token-limit gate. Pass the PR's target branch,
such as `--base origin/feature/<project>`. It defaults to local `origin/HEAD`, the default branch;
nothing is fetched. Explains warnings name the doc and paths and do not affect readiness.

The token-limit gate ([DR 069](../project/decisions/069-file-token-limit.md)) checks every file the
branch adds or changes against the merge base with that target, type changes included, committed,
uncommitted or untracked, tests included. A file over the limit (5,000 tokens by default, counted as
bytes ÷ 4) is a problem; an unchanged or deleted file is not checked. The ignore file
(`token-limit.ignore` at the project root by default) skips a file nobody writes by hand. Each entry
is an exact path from the project root, or a generated-directory glob ending in `/**`, under its own
`#` reason line holding text; a blank line ends a reason. An entry without a reason, of another
shape, or matching no file is a problem too. Both numbers are
[configuration](./configuration.md#fields). A target that cannot be compared is a problem, never a
pass: no `--base` and no `origin/HEAD`, a `--base` that does not resolve to a commit, or one that
shares no history with HEAD. Each says what to pass instead.

`--opening` checks a PR to open before its review. It needs `--body <file>` and keeps every other
check, but the body must still be waiting for its reviewer. Its one `## Independent review` section
ends the body and holds only these lines, blank lines aside:

```markdown
Pending independent review.

</details>
```

One `🤖 Generated with ...` line may follow. The check compares text and does not interpret Markdown:
a second such heading counts even in a code block, and `rubric/type:` anywhere in the body is refused
as a verdict. On success it prints one `ready to open:` line. Plain `--body` and `dydo merge` refuse
a pending body until the reviewer's PASS line replaces the pending one.

### dydo token-limit

Run the token-limit rule on its own, for CI and any stage without a PR.

```bash
dydo token-limit --base origin/feature/<project>   # gate the files changed against that target
dydo token-limit                                   # report the whole tree, advisory
dydo token-limit --base <ref> --json               # one JSON object instead of text
```

With `--base`, it applies the same changed-file gate as `dydo pr-ready`: each problem prints as one
`token-limit:` line on stderr and the exit is `1`. Without it, it lists every file over the limit,
and any ignore-file problem, as advisory, and exits `0`. A path outside a git work tree exits `2`.
The `Token limit` workflow runs it on every pull request against the PR's target and on each push
to `master` or a `feature/*` branch against what the push changed.

The tree must have no staged, unstaged or untracked files git does not ignore, and HEAD must have
an upstream and equal it. The upstream is read from the local remote-tracking ref; nothing is
fetched. Keep the body file in `dydo/agents/workspace/`, which git ignores, so it is not an untracked file
and the guard can read it from inside the tree. With `--body`, the body must name a ticket key (such as `DYD-123`) and hold a
`## Independent review` section with a parsable reviewer block, fenced or not:
`PASS - rubric/type: code; candidate <SHA>; base <SHA>`. The rubric must be `code`, `docs` or
`merge`; the candidate SHA must contain 7–40 hexadecimal digits and may be backticked. Fields start
after semicolons. `candidate: <SHA>` and `base: <SHA>` are also accepted, independently;
the canonical forms without colons remain valid. The dash after `PASS` may be a hyphen,
an en dash or an em dash. Prose-only PASS lines and missing or invalid candidate fields are refused
with the expected form. Base is optional: as in merge, an absent or unparsed base does not
invalidate the PASS. A parsed base uses the same SHA form. This uses the merge parser but checks grammar only: it does not
resolve review SHAs, match the candidate to HEAD or check base ancestry. Merge still applies
its own review, pin, ancestry and check policy.
Each problem prints as one `not ready:` line on stderr and the exit is `1`; a path outside a git
work tree is a problem too, and so is a `dydo.json` the warning scan cannot parse. When all hold, it prints one `ready:` line and exits `0`. The guard
runs the tree checks on `gh pr create`, `gh pr new`, `gh pr ready` and their `gh api` forms
([Guard System](../understand/guard-system.md)).

### dydo merge

Merge a reviewed PR into its `feature/*` branch with a merge commit. No option overrides a refusal. Into
the default branch the command merges only a two-way PR that also meets the rules in
[Merging into the Default Branch](./dydo-merge-into-master.md); a one-way one lands by the user's click.

```bash
dydo merge <pr> --match-head-commit <sha> --match-base-commit <tip> --dry-run   # every read and check; merges nothing
dydo merge <pr> --match-head-commit <sha> --match-base-commit <tip>             # merge exactly <sha> into the PR's base at <tip>
```

`--match-head-commit` takes the full 40-character SHA of the PR head: the commit the reviewer passed, or
a later one that adds only clean syncs. The PR head must equal it, and it is what merges. `--match-base-commit` takes the full 40-character SHA of the target branch tip
you pinned; read it from the branch ref (`git ls-remote origin refs/heads/<base>`), never from the
PR's `baseRefOid` or `base.sha`, which can name a tip the branch has since left. Both are required
and validated before any network call, the head pin first; a missing, short or non-hex value prints
`refused: --match-base-commit takes the full 40-character SHA of the target branch tip you pinned`.
There is no repository, base-selection or override option: the target is always the PR's base, and
the base pin only adds a refusal. In order, it checks:

- **Repository:** the one the `origin` remote of the located project's checkout names, as
  `HOST/OWNER/REPO`; the checkout's git top level must be the `dydo.json` folder. git runs without
  inherited `GIT_*` variables, and gh runs as `gh api` with `--hostname` set to origin's host and
  `GH_REPO` and `GH_HOST` removed. The PR must be in that repository.
- **A SHA already in the base first:** when its base (as below) holds the SHA, for a closed PR and
  for one GitHub still shows as open, in a dry run too, the run prints `already integrated` and exits `0`
  only if the SHA came in through a merge this command made: the tip its `Target-Tip` trailer names and
  the SHA as its only parents, and git's automatic tree. A merge made with GitHub's button has no such
  trailer and does not count. So a rerun after a landing or a lost answer is safe. A SHA
  that came in any other way exits `2`: the `error:` line names the merge it came in through and how that
  differs. When another PR built on this one was meant to bring it in, close this PR by hand; otherwise
  what landed needs merge review. A PR GitHub says is merged also exits `2` when no read of the branch
  shows its SHA within about four seconds. Any other closed PR is refused.
- **The PR:** not a draft, and from the same repository, not a fork.
- **Base:** outside [the default branch's route](./dydo-merge-into-master.md), refused when it is GitHub's
  `default_branch`, read fresh on every run, or the local `origin/HEAD` name, whatever the case; it must be `feature/` and one or more `/`-separated
  segments, each starting with a letter or digit (`[A-Za-z0-9][A-Za-z0-9._-]*`), and pass
  `git check-ref-format --branch`. An unreadable default branch is refused.
- **Head:** the PR head must equal the SHA.
- **Target tip:** the base's tip, read from `GET repos/<owner>/<repo>/branches/<base>`, must equal
  the pin, dry run or real; otherwise
  `refused: <base> is at <tip12>, not the pinned <pin12>; nothing merged - re-pin the target and re-contract`.
  A closed PR's reconcile does not compare this pin, since the run's own merge moved the tip.
- **Reverted work:** when the target reverted commits this branch builds on, git still counts them as
  merged, and a clean merge would leave them out without a word. The command looks at every such commit:
  the branch's own, whichever merge landed them, those of a branch it is stacked on, and those an earlier
  merge of a branch of this name landed. It refuses when a commit on the target says `reverts commit <SHA>`
  of such a commit or of a merge that carried it, or does exactly what `git revert` of the merge that
  landed it would. The refusal names the commits left out and the reverts, and prints the commands below.
  It ends once a commit exactly undoes each revert and no such commit is itself reverted, alone or with the
  merge that carried it; a message that claims so does not count.
  - **Not refused:** work only the branch itself reverted, and work whose revert landed in the same merge,
    since the target never held it. Work that the target reverted too is refused like any other; if the
    branch had synced that revert, the commands bring back what it had dropped, so drop it again after them.
  - **Unseen:** a revert reworked by hand whose message names nothing; work that landed by fast-forward;
    and work landed by a merge without the `Merge pull request #<n> from <owner>/<branch>` subject once
    the branch is rebased onto the target.
  - This check needs git 2.40.

  To land the work again, run the commands the refusal prints. They work whether or not the repair edits
  the reverted files:
  1. For each revert, oldest first, `git switch -c restore-<revert> <start>` and
     `git revert --no-edit <revert>`, then merge the restore before it. The start is the merge that
     brought the revert in, or the revert itself, whichever undoes it without a conflict.
  2. Merge `origin/<ticket branch>`, which holds the repair, then `origin/<target>`. Resolve and commit
     any merge that conflicts.
  3. Push the result where the last command says, the ticket branch or, for a landing PR, a branch of its own,
     and get it a new Review. If its PR has merged already, open a
     new one; GitHub never reopens a merged PR.

  To land only later work, without what was reverted, rebase its commits onto the target, on a branch of
  another name.
- **Review:** the PR body's `## Independent review` section, up to the next level-one or level-two
  heading, must hold a `PASS - rubric/type: <rubric>; ...` line whose `candidate` is the SHA: fenced,
  set as code or neither, a hyphen, en dash or em dash after `PASS`, the SHA possibly backticked. The `candidate`
  and `base` field names accept an optional colon before the whitespace and SHA. An abbreviated
  candidate of at least 7 hex digits counts only when GitHub resolves it to exactly the SHA. The
  rubric must be `code`, `docs` or `merge`, and a `FAIL` line for the same candidate refuses. When the
  PASS names a `base`, the target's tip must contain it; when it names none, a `note:` line says the
  base check was skipped, and a merge into the default branch is refused.
- **The Review ticket:** the verdict lives on the Review, and the PR's line points at it. Every usable
  PASS line for the commit must end with `; review <Review ticket>`: its key, its Linear link, or a
  Markdown link of either, and nothing else. The
  command reads that ticket from Linear with `LINEAR_API_KEY`, read-only. It must be Done, carry the
  label `Review` of the group `Type`, not be deleted, and hold in its comments a PASS line for the same
  commit, rubric and base, naming no other Review, and no FAIL line for it. A missing key, an unreachable or refusing Linear, a
  ticket it does not know and an incomplete answer all refuse with the reason; none passes silently, and
  `DYDO_LINEAR_ENDPOINT` has no effect here. Linear cannot show who reviewed, since agents share one
  user, so an independent reviewer stays the officer's to arrange.
- **A PASS on an ancestor:** without a PASS for the SHA itself, the command follows first parents back to
  the commit a PASS names. Every commit on the way must be a clean sync: a merge of two parents whose
  tree is git's automatic merge of them and whose second parent the target's tip contains. A
  `note:` line then names the reviewed commit. A commit of its own, a hand-shaped sync, a merge of
  anything the target lacks or a `FAIL` for any commit on the way needs a new Review.
- **The combined tree:** git's automatic merge of the pinned tip and the SHA
  (`git merge-tree --write-tree <tip> <sha>`), run in the checkout. A commit the checkout lacks is fetched
  from origin by its SHA, which moves no ref; a shallow checkout is refused. The merge runs without
  the repository's config or attributes, so no merge driver decides. A conflict is refused, naming the
  files and the fix: merge the target into the ticket branch, resolve it there, and get the resolution a
  new Review. A merge resolved by hand among the PR's own commits is the ticket's work, which the PASS on
  the head covers; the merge into the target itself is never shaped by hand, since only this tree lands.
- **Checks:** every check suite, latest check run and legacy commit status on the SHA is read to
  the last page. The fixed in-code inert-app list, matched by GitHub App slug, contains only
  `blacksmith-sh`. A listed app's suite is ignored only when its status is `queued`, `in_progress`,
  `pending`, `requested` or `waiting` and `latest_check_runs_count` is present as a valid integer
  zero. Unknown, missing or malformed status and missing or invalid count never establish the
  exception, even for `blacksmith-sh`. Every non-exempt suite is judged normally; any unfinished
  suite then refuses, whatever its run count. Unknown states always refuse.
  Suites and runs must finish with `success`,
  `neutral` or `skipped`; legacy statuses must be `success`. Every check the target's branch
  protection or rulesets require must be present, and one a ruleset ties to an app must be that app's run. A suite refusal names the app slug and status,
  for example `refused: checks on <sha12> are not green: circleci-checks queued`.
  With no suite left after the exception, the command refuses `no checks reported`.
  No ignored suite is hidden: a merge or dry run prints one
  `note: ignored inert app blacksmith-sh (queued, no runs)` line for each, and a checks refusal
  appends `; ignored inert app <slug> (<status>, no runs)` for each.
- **DYTEST:** a PR that changes source `dytest.profile.json` lists needs DYTEST's green for the combined
  tree on the pinned tip; any other PR merges and a `note:` says it is not covered. See
  [What `dydo merge` asks DYTEST](./dydo-merge-dytest.md).

Then it merges: `POST repos/<owner>/<repo>/merges` names the validated base and the SHA, so a later
retarget or push cannot change where or what lands. GitHub cannot make that call conditional on a
tip, so the command reads the branch ref again just before it, refusing as above on a mismatch. When
the pin is an ancestor of the SHA, where GitHub would fast-forward, it writes a two-parent commit (the
combined tree, which is the SHA's; parents the pin and the SHA) and moves the base atomically, only if it is still at the pin: GraphQL `updateRefs`
with `beforeOid` the pin, without force. A base that moved meanwhile, even to a commit in the SHA's
history, fails that move; the command then reads the branch ref again and, when the base is off the
pin, refuses with nothing merged. A base still at the pin is a tool error with GitHub's message. There
is no squash or rebase. Either way it then reads the merge that landed and checks that its parents are
the pin and the SHA, in that order, and its tree the combined tree. The commit message is `Merge pull request #<n> from <owner>/<head-ref>`, the
PR title, and the trailers `Dydo-Merge: dydo <version>; build <id>; commit <sha>`, `Reviewed-Candidate: <sha>`,
`Target-Tip: <pin>` and, for each PASS, `Review: <key> <URL of the verdict's comment>`.
`Reviewed-Candidate` is the commit the PASS names. `Dydo-Merge` names the build that ran, since two
builds can share a version: its id is the module version id the compiler derives from the assembly's
content, and its commit the one it was built from. A conflict (`409`) is
refused, to be resolved on the ticket branch by the change's own captain, and the resolution gets a new Review ([Linear Workspace Standard](./linear-workspace-standard.md#tickets)).

Output on stdout, the captain's merge receipt:
`merged PR #<n> (<sha12>) into <base> at <pin12> as <merge12>; PR marked merged: yes|pending|unverified`,
or `already integrated (no new merge commit): PR #<n> (<sha12>) is in <base>`, or for a dry run
`would merge <sha12> into <base> at <pin12> (PR #<n>)`. A `warning:` line follows when the default branch changed
during the run. There is no local log; git and the PR timeline are the record.

Exit `0` for a merge, a SHA already integrated, and a `--dry-run` whose checks pass. Each refusal
prints one `refused:` line on stderr and exits `1`; a missing PASS adds a `found PASS for <sha12>`
line for each other candidate the review section passed. A tool error prints one `error:` line and exits
`2`: gh missing or signed out, the network, an origin on an SSH alias host, or an unexpected GitHub
answer such as a `403`, `422` or ruleset rejection, with GitHub's message, or a commit git cannot
fetch or read. An answer that broke off counts as none, whatever its status: gh prints the status before it
reads the rest. So does a whole one without what the merge decides on: a list, all the rows GitHub counts in it, or a field
such as the PR's `state`. An empty list is an answer. When the answer to the write itself is lost and the
branch does not show what became of it, the line says the merge may have landed: rerun, which says whether it did. A
comparison GitHub answers with `404` is unknown: before the write it stops the merge, and after one it never reads as nothing
merged. A merge that landed with another first parent (the branch moved between the re-read and
GitHub's merge), another second parent or another tree also exits `2`: its `error:` line names the
merge, what it holds and what was expected, and says the merge landed and needs merge review. Never
retry it. A merge that succeeded exits `0` even when the PR could not be reread
(`unverified`) or GitHub had not yet marked it merged (`pending`: the command rereads a few times over
about four seconds, and never prints `no` after a successful merge).

`dydo init` and `--join` write narrow allow rules for both hosts (see [dydo init](./dydo-commands-core.md#dydo-init)),
and the guard lets a sub-agent run it: a change's officer runs it. The guard hard blocks
the other merge routes for every caller: raw `gh pr merge`, `gh api` and GraphQL merge calls, a
`git push` to the default branch and default-branch changes
([merge-route blocks](./../understand/guard-system-enforcement.md#also-enforced)); each refusal names `dydo merge`.
The Claude bash/Codex PowerShell parity gate is planned, pending in DYD-426; writing these rules or
shipping the blocks does not prove host parity.

---

## Related

- [CLI Commands Reference](./dydo-commands.md)
