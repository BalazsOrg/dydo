---
area: reference
type: reference
explains: ["Services/Merge/DytestGreen.cs", "Services/Merge/DytestScope.cs", "Services/Merge/DytestCoverage.cs", "Services/Merge/DytestProcess.cs"]
---

# What dydo merge asks DYTEST

[`dydo merge`](./dydo-commands-delivery.md#dydo-merge) lands a change to source that
[DYTEST](./dydo-commands-utilities.md#dydo-test) covers only on DYTEST's green for the combined tree, the tree that
lands. The rule is the same for a feature branch and for the default branch, in a dry run and a real one. To turn
DYTEST on in a project, see [Turn on DYTEST](../guides/turn-on-dytest.md).

## What is covered

A file is covered when the gate in `dytest.profile.json` is enabled, a pattern in `gate.sources` matches it, none in
`gate.exclusions` does, and DYTEST measures its type: C#, Python, TypeScript or JavaScript. Patterns mean what they
mean in DYTEST: `*` also crosses folders, and `[ab]` is one of those characters. `dydo merge` compares the pinned
target with the combined tree and reads the profile in both. On this page, source is a file of a type DYTEST measures.

Once a PR changes covered source, DYTEST judges every source file it changes, covered or not: a language without a
producer in the profile, or a method above the complexity limit, keeps the green away.

| The PR | What happens |
| --- | --- |
| changes covered source, and DYTEST is green | It merges. `note: DYTEST is green for the combined tree ...` names the run, how many tests it ran, the covered files and how many others are not covered. DYTEST 0.2.0 leaves out a changed test that names no feature, so compare the count with what you expect. |
| changes no covered source, or the project has no profile or no gate | It merges, from any folder. `note: not covered by DYTEST: ...` says why. dydo does not run `dytest`. |
| takes covered files away and changes none | It merges as not covered, and the note names them. |
| takes covered files away and adds source that is not covered | Refused. List the added source in the same PR, or add it in a PR of its own. New tests don't count as source. |
| changes a covered file and has it no longer covered | Refused, whether the profile drops it, excludes it or is gone. Change the profile in a PR of its own first. |
| changes source or the profile, and the profile cannot be read | Refused, with what is wrong. dydo reads only what decides coverage: the registry, the test roots and the gate's switch, sources and exclusions. A mistake it finds there never counts as covering nothing, unless the gate is turned off. DYTEST refuses more, such as a gate field it does not know, and dydo does not look for that. A PR that only repairs the target's broken profile merges. |

Code pasted into an existing file that is not covered is a change to that file, so it is not covered either.

Review changes to owners, test commands and producers. For each changed file still covered, `dydo merge`
takes the `owners` from every matching `gate.sources` entry in the combined tree's profile. It asks DYTEST
for each distinct owner with `--feature` and checks their top-level families in the receipt unless DYTEST
required a full run. A PR can change those owners without dropping coverage. The target's old owners
then need no green of their own.

## What stops a covered change

Not covered and not asked are different lines: none of these is ever shown as `not covered`.

| DYTEST's answer | Exit | What to do |
| --- | --- | --- |
| red | `1` | Fix the failures it lists on the ticket branch; the new head needs a new Review. |
| no green in this checkout | `1` | Run the steps below. |
| not installed | `1` | Install it with the command it prints, then run the steps. A `dytest` in the checkout itself is never used. |
| an error, an answer dydo cannot read, a green that ran no test, or none within 10 minutes | `2` | Follow the reason it gives; check that `dytest --version` says `0.2.0`. |

The refusal prints the steps with the real commits filled in. In a clean checkout of the project:

```bash
git switch --detach <target tip>
git merge --no-ff --no-edit <PR head>
# build the project, if its tests need a build
dydo test gate --base <target tip> --feature <feature>
```

These steps build and run the PR's code as you, and that code could write DYTEST's evidence itself. Run them only for
a PR whose code somebody has read; `dydo merge` asks DYTEST only after it has found the review.

Stay detached while running the gate. On a named branch, DYTEST 0.2.0 can use earlier runs
on that branch to choose the families, even a previous `--full`. A gate widens each feature to
its top-level family. A skipped case in that selection leaves evidence missing, so the merge
is refused. See [dydo's own profile](./coverage-tools-running.md#dytest-profile) for the
platform families we run separately.

Then run `dydo merge` again in the same folder. dydo runs none of this itself.

## When a green goes stale

A green holds for one tree in one folder, and `dydo merge` asks for it against the pinned target tip. It no longer
counts when:

- the target or the PR's head moves: that gives another combined tree, and `dydo merge` refuses a target that is off
  its pin;
- the checkout holds another commit's files or uncommitted changes;
- you run `dydo merge` in another folder, or the build output changed since the gate ran.

One gap is left. Into a feature branch, GitHub cannot tie its merge to a tip, so `dydo merge` reads the tip again right
before it writes. A target that moves in that instant still gets the merge. The command then says so, exits `2`, and
the landed merge needs a review. The route into the default branch has no such gap.

---

## Related

- [CLI Commands: Merge](./dydo-commands-delivery.md)
- [dydo merge into the default branch](./dydo-merge-into-master.md)
- [Turn on DYTEST](../guides/turn-on-dytest.md)
