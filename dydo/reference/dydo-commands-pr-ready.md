---
explains: ["Commands/PrReadyCommand.cs", "Services/PrReadyCheck.cs", "Services/ExplainsCheck.cs", "Services/Merge/IndependentReview.cs", "Commands/TokenLimitCommand.cs", "Services/TokenLimit*.cs", "Services/ShippedFiles.cs"]
area: reference
type: reference
---

# CLI Commands: PR Readiness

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

When a linked worktree inherits its docs from the parent, the comparison uses the linked worktree's branch.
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
shape, or matching no file is a problem too. A file of `skills/`, `third-party-notices/` or
`setup-skills.mjs` that a project holds as this dydo ships it, line endings aside, needs no entry; once
the project edits it, it counts. In dydo's own repository every file counts. Both numbers are
[configuration](./configuration.md#fields). A target that cannot be compared is a problem, never a
pass: no `--base` and no `origin/HEAD`, a `--base` that does not resolve to a commit, or one that
shares no history with HEAD. Each says what to pass instead.

The tree must have no staged, unstaged or untracked files git does not ignore, and HEAD must have
an upstream and equal it. The upstream is read from the local remote-tracking ref; nothing is
fetched. Keep the body file in `dydo/agents/workspace/`, which git ignores, so it is not an untracked file
and the guard can read it from inside the tree.

Like `dydo check` and the PR guard, this checks [changelog records](../project/changelog/_changelog.md)
in Git's index. Save older pages as UTF-8 and stage them with `git add`. Commit and push before opening the PR.

With `--body`, the body must name a ticket key (such as `DYD-123`) outside the `review` field. Without
`--opening` it must also hold a `## Independent review` section with a parsable reviewer block, fenced,
set as code or neither:
`PASS - rubric/type: code; candidate <SHA>; base <SHA>; review <Review ticket link>`. The rubric must be `code`, `docs` or
`merge`; the candidate SHA must contain 7–40 hexadecimal digits and may be backticked. Fields start
after semicolons. `candidate: <SHA>` and `base: <SHA>` are also accepted, independently;
the canonical forms without colons remain valid. The dash after `PASS` may be a hyphen,
an en dash or an em dash. Prose-only PASS lines and missing or invalid candidate fields are refused
with the expected form. So is a PASS line for HEAD that does not name one Review ticket. A PASS line for
another commit, such as an earlier round's, may lack one, as long as for at least one commit every PASS
line names one Review ticket. Base is optional: an absent or unparsed one does not invalidate the PASS.
The command reads these lines with the parser `dydo merge` uses, but checks their form only. Unlike
`dydo merge`, it does not read the Review ticket, resolve the SHAs on a line, ask for a PASS that covers
HEAD or check that the target holds the base.

Each problem prints as one `not ready:` line on stderr and the exit is `1`; a path outside a git
work tree is a problem too, and so is a doc the warning scan cannot read. So is a
`dydo.json` that cannot be read or parsed, unless it [lies outside the tree's repository](./configuration.md#dydojson). When all hold, it prints one `ready:` line and exits `0`. The guard
runs the tree checks on `gh pr create`, `gh pr new`, `gh pr ready` and their `gh api` forms
([Guard System](../understand/guard-system.md)).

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
a body that holds no PASS, a pending one included. On PASS the reviewer replaces the pending line with their
PASS line; neither command looks for a pending line left over.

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

---

## Related

- [CLI Commands Reference](./dydo-commands.md)
