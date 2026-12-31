---
area: general
type: decision
status: accepted
date: 2026-10-29
---

# 061 - Agents Merge Only into Feature Branches, Only through dydo merge

> **Amended by [065 - Review Placement and the Merge-Review Cut](./065-review-placement-and-the-merge-review-cut.md)**: the captain runs `dydo merge` with no merge review after it (§6); a PASS on an ancestor stands after clean syncs (§4); `dydo merge` checks the combined tree and DYTEST's receipt and refuses a hand-shaped merge; and a two-way landing PR merges AFK after the user's walkthrough acceptance (§1). The rest remains in force.

> **§1 amended by [071 - Hierarchy, Envoys and Captain Autonomy](./071-hierarchy-envoys-and-captain-autonomy.md)** for which merges into the default branch need the user: a two-way PR into master (an atomic ticket's PR or a Project's landing PR) merges AFK on complete evidence, merged by its captain; only one-way PRs and release tags need the user's click. [DYD-1207](https://linear.app/bodnar-balazs/issue/DYD-1207) lifts §2's default-branch refusal for that one route of `dydo merge`, under [its own rules](../../reference/dydo-merge-into-master.md). §7's guard blocks never stopped `dydo merge`, and stand for every other route. The rest remains in force.

An agent merges a reviewed PR into a `feature/*` branch through `dydo merge`, whose refusals are code
with no override flag. A merge into the default branch stays the user's click. Designed in
[DYD-417](https://linear.app/bodnar-balazs/issue/DYD-417), ruled on by Balazs on 2026-10-29 and
amended by the dydo admiral the same day and on 2026-11-04 (the target pin, see the Amendment).

## Context

Overnight mode's standing order 3 let admirals merge into their feature branch, never master, but
neither host could grant only that. On 2026-10-29 Claude Code's auto-mode classifier denied a
reviewed, green `gh pr merge` into an LC feature branch as "Merge Without Review", and Balazs merged
it by hand. The stopgap, a plain-English `autoMode.allow` entry, works by the classifier's judgment,
so nothing enforced "never master", and it covered only Claude and only LC. dydo itself blocked no
raw merge: only Claude's classifier had stopped agent merges.

Where the guarantee lives:

- **A guard rule on `gh pr merge`.** A hook sees only text: it cannot learn a PR's base without a
  network call in the hot path, nor stop the base changing between its check and gh's merge.
- **A dydo command** that owns the whole operation, behaves the same under both hosts and takes one
  narrow allow rule. Chosen.

Where the reviewer's PASS is read:

- **The PR body's `## Independent review`**, where doctrine already puts it verbatim; the same
  `GET pulls/{n}` returns the base, the head and the state. Chosen.
- **Linear:** a second network dependency and a Linear key in every agent environment, and no
  harder to forge, since the same agents write those comments.
- **A local receipt:** per machine, invisible to the user, and as writable.

A GitHub ruleset on each default branch would have closed the default-branch-switch race
server-side. Balazs ruled it unnecessary.

## Decision

1. **One path.** Agents merge only into `feature/*` branches, and only through
   `dydo merge <pr> --match-head-commit <sha40> --match-base-commit <sha40> [--dry-run]`. A merge
   into `master`, `main` or the default branch is the user's click.
2. **Refusals in code, no override.** The command takes no repository, base-selection or override
   option; `--match-base-commit` only adds a refusal. The repository is the one the checkout's
   `origin` names, and the target is the PR's base. That base's tip, read from its branch ref and
   never from the PR's `base.sha`, must equal the pin; the pin reaches a write only as the merge's
   first parent and as the tip the base must still hold for the two-parent ref move. The base must match a fixed `feature/*` pattern and git's branch-name rule, and is
   refused when it is GitHub's default branch, read fresh, or the local `origin/HEAD` name. The PR
   head must equal the reviewed SHA, which is exactly what merges. A closed PR is refused unless its
   SHA is already in its feature base (reconcile-first, exit 0 `already integrated`, comparing no
   pin, since the run's own merge moved the tip). Draft and fork PRs are refused.
3. **Merge commits only.** `POST /merges`, or an explicit two-parent commit where GitHub would
   fast-forward. No squash or rebase path exists.
4. **The PASS comes from the PR body, bound to the SHA.** The `## Independent review` section must
   hold a `code`, `docs` or `merge` PASS whose candidate is the SHA, an abbreviation counting only
   when GitHub resolves it to exactly that SHA, and no FAIL for it. A PASS that names a base needs
   that base inside the target.
5. **CI is green, with a fixed inert-app exception.** Every check suite, latest check run and
   legacy status on the SHA must finish green, and every check the target requires must be present.
   The in-code inert-app list, keyed by GitHub App slug, contains only `blacksmith-sh`: it leaves a
   queued suite with zero runs on every dydo and LC commit. Its suite is ignored only when its
   status is `queued`, `in_progress`, `pending`, `requested` or `waiting` and
   `latest_check_runs_count` is present as a valid integer zero. Unknown, missing or malformed
   status and missing or invalid count never establish the exception, even for `blacksmith-sh`.
   Every non-exempt suite is judged normally; any unfinished suite then refuses, whatever its run
   count. Unknown states always refuse.
   A suite refusal names the app slug and status, for example
   `refused: checks on <sha12> are not green: circleci-checks queued`.
   With no suite left after the exception, the command refuses `no checks reported`.
   Adding an app to the list is a code change with review.
6. **Crew may run it.** The Merge Sub-ticket's code-writer runs it, then a fresh merge reviewer
   judges its merge SHA. The guard allows `merge` in its worker lane: it cannot tell roles apart,
   and doctrine gives the merge to that crew. Decided by the admiral; reversible.
7. **Guard hard blocks on the other routes; shipped in
   [DYD-425](https://linear.app/bodnar-balazs/issue/DYD-425).** The guard refuses these paths for
   every caller, top-level or sub-agent: raw `gh pr merge` into any base, since it cannot read a PR's
   base offline; `gh api` on `pulls/<n>/merge`, `merge-async` or `merges`, and GraphQL
   `mergePullRequest`, `enablePullRequestAutoMerge` or `mergeBranch`; a `git push` that updates
   `master`, `main` or the branch the local `origin/HEAD` names; and default-branch changes
   (`gh repo edit --default-branch`, a `gh api` PATCH of the repository with `default_branch`). Each
   refusal names `dydo merge`. The exact reading and its residuals are in
   [Guard System](./../../understand/guard-system-enforcement.md#also-enforced).
8. **Claude/Codex parity is a requirement; its gate, delivered in
   [DYD-426](https://linear.app/bodnar-balazs/issue/DYD-426), passed in the dydo repository.** Both
   hosts must get the same privileges and the same allow or block outcome for the same command.
   `dydo init` and `--join` write `Bash(dydo merge:*)` and `PowerShell(dydo merge:*)` for Claude
   and a `prefix_rule` for `dydo` and `dydo.exe merge` for
   Codex. The gate runs the command matrix through a Codex session and a Claude session, in the main
   checkout and in a fresh T3 worktree; any mismatch is a blocker. It was planned with Codex in
   PowerShell; Balazs moved it to Linux, both hosts in bash
   ([DYD-572](https://linear.app/bodnar-balazs/issue/DYD-572)), and Windows PowerShell stays covered
   by the DYD-425 guard tests and the Windows CI job. Run r1 on 2026-11-05 matched on every row: the
   harness and the verbatim rows were in `DynaDocs.Tests/HostCanaries/merge-parity/`, which commit
   `6225915e4` deleted; its parent commit holds them. Neither the
   allow-rule delivery nor the shipped blocks of decision 7 establish this parity on their own.
   Merging on one host only is not an outcome.

## Consequences

- Guards stop accidents, not rogue agents. Accepted residuals:
  - **A forged PR body.** Any agent with the gh token can edit it. Hardening would need a distinct
    reviewer identity, such as a GitHub App submitting an approving review.
  - **Wrapped or opaque shell payloads.** The shipped blocks read a wrapper's command string
    (`bash -c`, `eval`, `pwsh -Command`, `cmd /c`, `env -S`, `ssh`, `watch`) and refuse it for the
    route it holds. They remain a text-reading limitation: an `-EncodedCommand` or nesting past eight
    wrappers is not decoded, a GraphQL query or API body read from a file or stdin
    (`-F query=@file`, `--input`) is not read, and aliases, functions, scripts and unrecognised
    programs are not followed. A bare `git push`, or one naming only its remote, is followed to the
    current branch's upstream (`branch.<name>.merge`) and refused when that is the default branch; a
    destination only a `remote.<name>.push` refspec or `push.default` sets is not followed.
  - **A workflow that registers late**, after every other check has finished green. A listed inert
    app registering a real suite before its runs exist is also ignored when its status is `queued`,
    `in_progress`, `pending`, `requested` or `waiting` and `latest_check_runs_count` is present as a
    valid integer zero; an unlisted app's unfinished suite refuses even with zero runs.
  - **The default-branch-switch race:** an admin switching the default branch to the feature branch
    during a run. The command re-reads `default_branch` after merging and warns when it changed. The
    guard refuses an agent's `gh repo edit --default-branch` and `gh api` PATCH with `default_branch`,
    but it sees only agent tool calls: a switch outside them still passes. So does one by a path it
    does not read: a body read from a file or stdin, an alias, function, script or unrecognised
    program, anywhere; an `-EncodedCommand` or nesting past eight wrappers only outside a git tree,
    since inside one the PR-ready check refuses them unread.
  - **The `POST /merges` window.** GitHub cannot make that merge conditional on a tip. The command
    re-reads the ref just before the call and checks the merge's first parent after it, so a branch
    that moves inside that window still takes the merge: the command exits `2` naming both SHAs, and
    the merge review judges its actual parents. The two-parent path has no window: it moves the
    base atomically, only if it is still at the pin (GraphQL `updateRefs` with `beforeOid` the pin),
    without force. An unforced `PATCH git/refs` would not do, since it accepts any fast-forward, and
    a tip another merge moved into the SHA's history still fast-forwards to the merge commit.
- The merge SHA is the candidate for the combined gates and the merge review. A conflicted merge
  stays the Merge code-writer's local merge.
- The command's stdout line, which names the pinned tip, and the merge commit's `Target-Tip` trailer
  are the merge evidence. Git and the PR timeline are the record; there is no local log.
- A repository whose CI does not run on PRs into `feature/*` gets every merge refused until it does.
- The stopgap `autoMode.allow` entry and the user-level `Bash(gh pr merge:*)` allow rule go only
  after the DYD-426 parity gate passes in LC; the user removes them. The gate passed in the dydo
  repository on 2026-11-05; its LC run is not recorded here.

## Amendment - 2026-11-04: the target pin (DYD-523)

The DYD-521 merge receipt trusted the PR's `baseRefOid`, a tip the feature branch had left hours
before, so the reviewed target and the merged one differed
([DYD-523](https://linear.app/bodnar-balazs/issue/DYD-523)). Balazs delegated the call to the
admiral on 2026-11-04, who chose a required `--match-base-commit`: decisions 1 and 2 read as above,
and the POST-path window joins the accepted residuals. The pin keeps decision 2's guarantee because
it can only refuse; the target stays the PR's base, and the command's own output, not PR metadata,
records the tip it merged onto.

## Amendment 2026-12-13 - who merges a change

[DR 065](./065-review-placement-and-the-merge-review-cut.md) already replaced
§6's assignment of the merge to a crew writer and removed the review after a
feature merge. The two DYD-1621 rulings of 2026-12-02 change who takes the
handoff and how this record describes a conflict.

On [who merges](https://linear.app/bodnar-balazs/issue/DYD-1621#comment-a2a1f47d-7d53-4395-93f5-34d2d1dfec56),
Balázs said "let's keep yesterdays ruling". The recorded application supersedes
the assignment to "the captain" in the §6 amendment and "its captain" in the §1
amendment where a writer hands back a change for its own Review and merge.
The writer makes the change mergeable and hands it back. Its ticket stays
`In Progress`, since `In Review` was dropped on 26 December 2026 ([DYD-2862](https://linear.app/bodnar-balazs/issue/DYD-2862)).
The writer's
officer opens the Review beside the work ticket and, on a PASS, performs the
merge where this record permits it. Merge is the officer's resource.

On 14 December 2026 Balázs limited the officer to two-way PRs. On
[who merges which PR](https://linear.app/bodnar-balazs/issue/DYD-1619#comment-eeb5a879-29df-43a8-b4dd-ac9c529d53bb)
the words were "And of course one door prs require me." The
[approval of the wording](https://linear.app/bodnar-balazs/issue/DYD-1619#comment-93b66df5-d69f-446f-8397-1f1515b723ae)
was "Blessed". Only the user merges a one-way PR. The approved Merge resource applies this
to `feature/*` branches too. The officer merges only an authorised two-way PR. After either
merge the officer verifies the result and closes the change with its included parts.

On [Merge as a ticket Type](https://linear.app/bodnar-balazs/issue/DYD-1621#comment-03f160eb-f5f2-4f4d-942d-9c011c0219b2),
Balázs said "Drop it then." The recorded decision retires the Merge Type and
label. The "Merge Sub-ticket" in §6 is historical. A change can reach Done
only once it has merged.

This supersedes the assignment to a "Merge code-writer" in Consequences. If
the merge no longer goes cleanly, the officer returns the change to its writer.
The change's own captain resolves the conflict on the ticket branch. A conflict
too large for that captain goes to a sub-ticket of the change with the same
Type as the change. The new head gets a fresh Review scoped to the resolved
hunks before the officer merges.

The target and head pins, evidence requirements, user decisions and walkthrough
acceptance still stand. This amendment grants no permissions. The §7 blocks
remain in force, and so does the §2 refusal, except on the one default-branch
route [DYD-1207](https://linear.app/bodnar-balazs/issue/DYD-1207) built, under
[its own rules](../../reference/dydo-merge-into-master.md).

## Related

- [CLI Commands](./../../reference/dydo-commands-delivery.md#dydo-merge) - The command's exact contract
- [Configuration](../../reference/configuration.md#hook-configuration) - The allow rules init writes
- [Working-Tree Contract](../../guides/working-tree-standard.md) - Who integrates a Project ticket
- [DR 056 - Claude Guard in Committed Settings](./056-claude-guard-in-committed-settings.md)
