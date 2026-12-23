---
area: reference
type: reference
explains: ["Services/Merge/PullRequestMerge.Master.cs", "Services/Merge/DoorLine.cs"]
---

# CLI Commands: Merging into the Default Branch

[dydo merge](./dydo-commands-delivery.md#dydo-merge) merges a two-way PR into the default branch without
the user's click once its evidence is complete. Every other PR into that branch waits for the user, and
when the command cannot tell, it refuses. The command line is the one for a feature branch, and no option
overrides a refusal.

## What it asks

Every rule of a merge into a `feature/*` branch holds: the PR, both pins, reverted work, the review and its
ticket, a PASS on an ancestor, the combined tree and the checks. On top of those:

- **The branch.** The PR's base is GitHub's default branch, read fresh, it is named exactly `master` or
  `main`, and the local `origin/HEAD`, when set, names it too. Any other default branch is refused, and so
  is `master` or `main` where it is not the default.
- **The door.** The body's first line is `**Door:** two-way`, alone or followed by a full stop and more
  text. It names nothing one-way, and no other line of the body is a door line. A PR declared one-way, one
  without a door and one with an unclear door are refused.
- **What guards the branch.** The PR changes no path that `guardPaths` lists, and never `dydo.json`
  itself. The list is read from `dydo.json` in the pinned commit of the default branch, so a PR cannot
  take itself off it. A moved file counts under both its names. Without a readable list, every PR is refused.
- **The branch's rules.** The branch has no classic branch protection, and its rulesets ask for nothing but
  required status checks, no deletion and no force push. GitHub lets some accounts past a rule such as a
  required pull request, so the command refuses rather than rely on GitHub to stop it.
- **Current master.** The head holds the pinned tip. The tree that lands is then the head's own, and the
  head's CI ran on it. Otherwise merge the default branch into the PR's branch, wait for CI and rerun: a
  clean sync keeps the PASS.
- **The reviewed base.** Each PASS names the base it was reviewed against, and the pinned tip contains it.

Right before it writes, the command reads the PR again and refuses one that changed meanwhile. It then
writes the two-parent commit and moves the branch from the pinned tip only, so a branch that moved is left
as it is: `refused: master moved or no longer exists on <repo>; nothing merged - rerun`. It never uses
GitHub's own merge call here, which cannot be tied to a tip.

## What it does not check

It prints one `note: not checked:` line, dry run or real, for each of these:

- a green DYTEST receipt for the combined tree, which it cannot ask for yet;
- when the PR's branch is a `feature/*` branch, the user's acceptance at the landing walkthrough. That
  comes before the merge, and its officer makes sure of it.

A door line can be wrong and the command cannot tell, so the reviewer judges it against the one-way kinds
in the [Working-Tree Standard](../guides/working-tree-standard.md#merging).

## Landing a feature branch

A landing PR brings many merged PRs at once and lands on its own review, not on theirs. It needs one Review
of the feature branch's head with the default branch merged in, green CI on that head, and the door line.
A landing that changes what guards the default branch is one-way, so the user clicks it.

When the default branch reverted an earlier landing, the printed commands push the restore to a branch of
its own. It reaches the feature branch by a PR.

## The list

`guardPaths` in `dydo.json` is an array of paths from the project root: a file, a folder with everything
below it, or a glob with `*` and `**`. The user decides each entry, and an empty array is a decision too.

```json
{
  "guardPaths": [".github/", ".claude/settings.json", ".codex/", "dydo/files-off-limits.md"]
}
```

List what decides which changes reach the default branch: CI and release workflows, the files that wire the
guard, off-limits lists, and the scripts and settings your required checks run. Add paths whose change a
revert cannot undo, such as a database migrations folder. An entry that starts with `/`, `./` or `../` would
match nothing, so it makes the whole list unreadable.

---

## Related

- [CLI Commands: PR Readiness and Merge](./dydo-commands-delivery.md)
- [Working-Tree Standard](../guides/working-tree-standard.md)
- [Configuration](./configuration.md#fields)
- [DR 061 - Agents Merge Only into Feature Branches](../project/decisions/061-agents-merge-only-into-feature-branches.md)
