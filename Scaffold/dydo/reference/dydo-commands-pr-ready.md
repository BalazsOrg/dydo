---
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
whose explanatory doc was not updated. It defaults to local `origin/HEAD`; nothing is
fetched. Warnings name the doc and paths and do not affect readiness.

It also checks the size of every file the branch adds or changes against that target. Set the limit
with `tokenLimit.tokens` in `dydo.json` (default 5,000 tokens, counted as bytes ÷ 4).
Split an oversized file, or list a file nobody writes by hand
in the project's ignore file, its exact path under a `#` line with the reason. That is `token-limit.ignore` at
the project root, unless `tokenLimit.ignoreFile` in `dydo.json` names another. A skill file
the project holds as this dydo ships it needs no entry. `dydo token-limit --base <ref>` runs the check alone.

The tree must have no staged, unstaged or untracked files git does not ignore, and HEAD must have
an upstream and equal it. The upstream is read from the local remote-tracking ref; nothing is
fetched. Keep the body file in `dydo/agents/workspace/`, which git ignores, so it is not an untracked file
and the guard can read it from inside the tree.

Like `dydo check` and the PR guard, this checks [changelog records](../project/changelog/_changelog.md)
in Git's index. Save older pages as UTF-8 and stage them with `git add`. Commit and push before opening the PR.

With `--body`, the body must name a ticket key (such as `DYD-123`) outside the `review` field. Without
`--opening` it must also hold a `## Independent review` section with the reviewer's line, fenced, set as
code or neither:
`PASS - rubric/type: code; candidate <SHA>; base <SHA>; review <Review ticket link>`. The base is optional,
and the dash after `PASS` may be a hyphen, an en dash or an em dash. A PASS line for HEAD that does not
name one Review ticket is refused. A PASS line for another commit, such as an earlier round's, may lack
one, as long as for at least one commit every PASS line names one Review ticket. The command checks the
form of these lines only. Unlike `dydo merge`, it does not read the Review ticket, resolve the SHAs on a
line, ask for a PASS that covers HEAD or check that the target holds the base.

Each problem prints as one `not ready:` line on stderr and the exit is `1`; a path outside a git
work tree is a problem too, and so is a doc the warning scan cannot read. So is a `dydo.json` that cannot be
read or parsed, unless it lies outside the tree's repository. When all hold, it prints one `ready:` line and exits `0`. The guard
runs the tree checks on `gh pr create`, `gh pr new`, `gh pr ready` and their `gh api` forms ([dydo guard](./dydo-commands-guard.md#dydo-guard)).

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

---

## Related

- [CLI Commands Reference](./dydo-commands.md)
