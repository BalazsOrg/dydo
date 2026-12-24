---
area: reference
type: reference
explains: ["Services/Merge/DytestGreen.cs", "Services/Merge/DytestCoverage.cs", "Services/Merge/DytestProcess.cs"]
---

# What dydo merge asks DYTEST

[`dydo merge`](./dydo-commands-delivery.md#dydo-merge) lands a change to source that
[DYTEST](./dydo-commands-utilities.md#dydo-test) covers only on DYTEST's green for the combined tree, the tree that
lands. The rule is the same for a feature branch and for the default branch, in a dry run and a real one. To turn
DYTEST on in a project, see [Turn on DYTEST](../guides/turn-on-dytest.md).

## What is covered

A file is covered when a pattern in `gate.sources` of `dytest.profile.json` matches it, the gate is enabled, and
DYTEST measures its type: C#, Python, TypeScript or JavaScript. In a pattern `*` also crosses folders, as in
DYTEST. `dydo merge` compares the pinned target with the combined tree and reads the profile in both.

| The PR | What happens |
| --- | --- |
| changes covered source, and DYTEST is green | It merges. `note: DYTEST is green for the combined tree ...` names the run, how many tests it ran, the covered files and how many others are not covered. DYTEST 0.2.0 leaves out a changed test that names no feature, so compare the count with what you expect. |
| changes no covered source, or the project has no profile or no gate | It merges, from any folder. `note: not covered by DYTEST: ...` says why. dydo does not run `dytest`. |
| deletes covered source and changes none | It merges as not covered, and the note names the deleted files. DYTEST checks only files that remain. |
| changes a file and takes it off the list | Refused. Change the list in a PR of its own first. |
| holds a profile dydo cannot read | Refused, with what is wrong. A PR that repairs the target's broken profile merges. |

## What stops a covered change

Not covered and not asked are different lines: none of these is ever shown as `not covered`.

| DYTEST's answer | Exit | What to do |
| --- | --- | --- |
| red | `1` | Fix the failures it lists on the ticket branch; the new head needs a new Review. |
| no green in this checkout | `1` | Run the steps below. |
| not installed | `1` | Install it with the command it prints, then run the steps. |
| an error, or an answer dydo cannot read | `2` | Follow the reason it gives; check that `dytest --version` says `0.2.0`. |

The refusal prints the steps with the real commits filled in. In a clean checkout of the project:

```bash
git switch --detach <target tip>
git merge --no-ff --no-edit <PR head>
# build the project, if its tests need a build
dydo test gate --base <target tip> --feature <feature>
```

Then run `dydo merge` again in the same folder. dydo runs none of this itself, since it cannot know how a
project builds.

## When a green goes stale

A green holds for one tree, one target tip and one folder. It no longer counts when:

- the target or the PR's head moves, which gives another combined tree. `dydo merge` also refuses a target that
  is off its pin, up to the moment it writes;
- the checkout holds another commit's files or uncommitted changes;
- you run `dydo merge` in another folder, or the build output changed since the gate ran.

---

## Related

- [Delivery commands](./dydo-commands-delivery.md)
- [dydo merge into the default branch](./dydo-merge-into-master.md)
- [Turn on DYTEST](../guides/turn-on-dytest.md)
