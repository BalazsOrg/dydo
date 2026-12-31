---
area: reference
type: reference
explains: ["Services/Merge/PullRequestMerge.Master.cs", "Services/Merge/DoorLine.cs"]
---

# CLI Commands: Merging into the Default Branch

The writer's officer uses [dydo merge](./dydo-commands-delivery.md#dydo-merge) for an unreserved two-way PR
once its evidence is complete. An eligible PR that lacks some evidence goes back to its
officer: sync, wait for CI or get the review, then rerun. Every other PR into that branch waits for the user,
and when the command cannot tell, it refuses. The command line is the one for a feature branch, and no
option overrides a refusal.

## What it asks

Every rule of a merge into a `feature/*` branch holds: the PR, both pins, reverted work, the review and its
ticket, a PASS on an ancestor, the combined tree and the checks. On top of those:

- **The branch.** The PR's base is GitHub's default branch, read fresh, it is named exactly `master` or
  `main`, and the local `origin/HEAD`, when set, names it too. Any other default branch is refused, and so
  is `master` or `main` where it is not the default.
- **The door.** The body's first line is `**Door:** two-way`, alone or followed by a full stop and more
  text. The body has the words door and two-way nowhere else, and one-way nowhere, not even to deny it or
  inside a link. Any other body is refused. The refusal quotes a one-way, or a door or two-way
  the body holds more than once, with the text around it; it does not quote a single one in the wrong place. The command reads those words only: a doubt put in other
  words is the reviewer's to catch.
- **What guards the branch.** The PR changes no path that `guardPaths` lists, and never a `dydo.json` in any
  folder, whatever the case, since dydo reads the nearest one. A name counts as
  a listed path when it differs from it only by case, by invisible characters, by Unicode's composed form (NFC), such as
  an accent written as one character or two, or by a letter that folds to ASCII: `ſ`, `ß`, the Kelvin sign and the
  ligatures from `ﬀ` to `ﬆ`. Any other name is another path, such as `.githubé` or the Windows short name `GITHUB~1`.
  Case is compared letter by letter as .NET does it, which leaves out special forms such as the Greek final sigma: with
  `οδος/` listed, `ΟΔΟΣ/` is another path. A name counts as `dydo.json` when only case, a long s
  and characters outside ASCII set it apart. The list
  is read from `dydo.json` in the pinned commit of the default branch, so a PR cannot take itself off it. A moved file counts under both its names. Without a readable list, or with
  an entry that matches no file there, every PR is refused.
- **The branch's rules.** The branch has no classic branch protection, and its rulesets ask for nothing but
  required status checks, no deletion and no force push. A required check that names an app counts only when
  that app ran it. GitHub lets some accounts past a rule such as a
  required pull request, so the command refuses rather than rely on GitHub to stop it.
- **Current master.** The head holds the pinned tip. The tree that lands is then the head's own, and the
  head's CI ran on it. Otherwise merge the default branch into the PR's branch, wait for CI and rerun: a
  clean sync keeps the PASS.
- **The reviewed base.** Each PASS names the full SHA of the base it was reviewed against. The pinned tip
  contains that base, and the base contains everything of the default branch that the reviewed commit holds.
  So after merging the default branch into a PR, review it against the commit you merged: against an older
  base, the diff cannot show what the merge dropped. A PASS on a commit that has two merge bases with the
  default branch is refused too; sync, and get the head a Review against the pinned tip.

Right before it writes, the command reads the PR again and refuses one that changed meanwhile. It then
writes the two-parent commit and moves the branch from the pinned tip only, so a branch that moved is left
as it is: `refused: master moved or no longer exists on <repo>; nothing merged - rerun`. It never uses
GitHub's own merge call here, which cannot be tied to a tip.

## What it does not check

When the PR's branch is a `feature/*` branch, it prints a `note: not checked:` line, dry run or real, for the
user's acceptance at the landing walkthrough. That comes before the merge, and its officer makes sure of it.

A door line can be wrong and the command cannot tell, so the reviewer judges it against the one-way kinds
in the [Working-Tree Standard](../guides/working-tree-standard.md#merging).

## Landing a feature branch

A landing PR brings many merged PRs at once and lands on its own review, not on theirs. It needs one Review
of the feature branch's head, against the default branch, green CI on a head that holds the default branch's
tip, and the door line. The command accepts a clean sync after the PASS. If the landing head or proposed
tree changes, the officer requires fresh review, Walkthrough and acceptance.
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
revert cannot undo, such as a database migrations folder.

An entry that matches no file on the default branch guards nothing, so the command names it and refuses every
PR until the user corrects the list. That catches a typo, a leading `/` or `./`, and the `{a,b}` and `[a]`
forms, which are read as plain text. When the last file an entry names is deleted, take the entry off the list
in the same PR.

---

## Related

- [CLI Commands: Merge](./dydo-commands-delivery.md)
- [Working-Tree Standard](../guides/working-tree-standard.md)
- [Configuration](./configuration.md#fields)
- [DR 061 - Agents Merge Only into Feature Branches](../project/decisions/061-agents-merge-only-into-feature-branches.md)
