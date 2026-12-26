---
area: project
type: decision
status: proposed
date: 2026-12-25
applies: [dydo-efficiency, dydo-verification-independent-evidence]
---

# 076 - A DYTEST Green Only Where DYTEST Covers the Source

> **Proposed, not decided.** It waits for Balazs's yes. The date and the words of that answer go here.

`dydo merge` requires DYTEST's green receipt on the combined tree only when a pull request changes
source that the project's `dytest.profile.json` has DYTEST check. Every other pull request lands with
a note that DYTEST did not cover it, and is never shown as green. This narrows decisions 16 and 18 of
[DR 065](./065-review-placement-and-the-merge-review-cut.md), which ask for a green before every
merge. The rest of both stands. Recorded under
[DYD-4288](https://linear.app/bodnar-balazs/issue/DYD-4288).

---

## Context

DYTEST gives no green to a change without source code. Of the last 40 pull requests merged into dydo's
feature branch by 23 December, 31 changed only docs, skills or tests
([count on DYD-3496](https://linear.app/bodnar-balazs/issue/DYD-3496)). Under DR 065 as written, none
of those could have merged.

On 24 December Balazs was asked whether the full mutation check has to pass before 4.0.0, and was
shown this with the question, as the note under R23 of the
[4.0.0 spec](https://linear.app/bodnar-balazs/document/spec-dydo-400-08326afbb349) records it:

> Start small. 4.0.0 proves it on the code of `dydo test` and `dydo merge`, and the full check moves to
> 4.0.1. `dydo merge` would demand a DYTEST pass only for code DYTEST covers and call the rest 'not
> covered'. The spec asks for a pass on every merge.

Balazs's answer
([DYD-1076](https://linear.app/bodnar-balazs/issue/DYD-1076#comment-a5e0b2c3-92ae-454e-8e20-44f8dee14a57)):

> I'd say that it should be working reliably in small and that should mean that it can work big as
> well. We don't need to postpone things so we tick boxes within Dydo itself. But we should be
> confident that we don't ship something that's dead on arrival. It needs not be perfect, but it has
> to be reasonably good enough.

The coordinator read that as a yes to this gradual start, and it was built. The answer does not name
the merge rule, so this record asks for it by name.

## Decision

1. A pull request that changes source the profile covers lands only on DYTEST's green for the combined
   tree.
2. Every other pull request lands with the note "not covered by DYTEST", never as green. That holds
   for a project without a profile too.
3. A merged change is Done when hosted CI is green on the merge SHA and, for covered source, DYTEST
   holds a green receipt on the merge tree.

## Consequences

- Little is covered at first. What DYTEST does not cover rests on the Review and hosted CI, as before.
  Coverage grows as a project lists more source.
- How the code tells covered from not covered, and when it refuses instead of guessing, is in
  [What dydo merge asks DYTEST](../../reference/dydo-merge-dytest.md). Those details were settled while
  building and are not part of this decision.
- DR 065 needs a note that points here. It is over the file token limit, so it has to be split before
  it can be edited.

## Related

- [DR 065 - Review Placement and the Merge-Review Cut](./065-review-placement-and-the-merge-review-cut.md)
- [Working-Tree Standard](../../guides/working-tree-standard.md)
