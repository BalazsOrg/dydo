---
area: project
type: decision
status: accepted
date: 2026-11-17
applies: [dydo-verify-own-work, dydo-verification-independent-evidence, dydo-everything-evolves, dydo-efficiency]
weighed: ['dydo-efficiency over dydo-verify-own-work, because "one of the big mistakes I made is that I set a coverage gate", accepting that "until Mutation lands, the only gate on test quality is the red check"']
---

# 068 - The Gate Set: Mutation Over Coverage, Changed Files Only

> **Amended 2026-11-18:** [the accepted amendment below](#amendment-2026-11-18---the-runner-and-selected-tests) settles both questions left open under Supersedes and amends. Those passages record the earlier uncertainty.

> **Amended by [075 - What dydo Ships: Stack Records, Lint Packages and Hooks](./075-what-dydo-ships-stack-records-lint-packages-and-hooks.md)** (2026-12-08): G5's changed-files-only reasoning no longer covers adopting a lint rule or a hook; adopting one includes making the whole project pass it in the same change (075 decision 4). G5 still governs the other static gates, and the rest remains in force.

> **Amended 2026-12-09:** [the amendment below](#amendment-2026-12-09---coverage-is-a-metric) completes G1: coverage is a metric, and a coverage run fails only on its own failed tests. It settles what Supersedes and amends left open about DR 048's amendments' measurement rules: they place a report, never a gate.

> **Amended 2026-12-26:** [the amendment below](#amendment-2026-12-26---mutation-testing-is-a-tool) replaces G4: mutation testing is a tool, never a gate.

Coverage stops being a gate and becomes a report. HCRAP is dropped. Mutation is the gate on test
quality. Every static gate checks changed files only, at every stage, the landing included. The
other statics stay as [DR 048](./048-one-level-static-gates-certainly-wrong-no-escape-hatch.md) set
them. Decided by Balazs in grilling G on 2026-11-16/17, rules G1-G6 and D1-D2 of the
[DYD-971 DECIDED](https://linear.app/bodnar-balazs/issue/DYD-971#comment-022a5db3-9f53-4ab1-aec8-d88569caab56).
Recorded under [DYD-1138](https://linear.app/bodnar-balazs/issue/DYD-1138);
[approved by Balazs on 2026-11-17](https://linear.app/bodnar-balazs/issue/DYD-1138#comment-66f49999-18d5-4bb9-86d6-e41dc836cbdb)
(F10).

---

## Context

DR 048 gated every module on line and branch coverage floors and on HCRAP, beside the statics. His
verdict on that: "one of the big mistakes I made is that I set a coverage gate." Introducing it was
"literally a marathon to write that many tests to keep up with it", and unrelated failures failed
tickets until the rule was overruled.

[DR 067](./067-what-tests-are-for.md) settles what tests are for: a gate number never earns a test
its place (T1). This record settles the gates. The file token limit, a further static gate placed
per rule 5, is DR 069's.

## Decision

1. **Coverage is a report, not a gate (G1).** Coverage floors are dropped as a gate. Coverage
   becomes a report: changed code that no selected test reaches, for the reviewer and the
   dashboard. Coverage stays useful as information "if the agents are exposed to a quick way to get
   it", so a fast, on-demand coverage query is a feature, not a gate.
2. **HCRAP is dropped (G2):** "let's drop it". Cognitive complexity carries the structure part.
3. **The other statics are unchanged (G3):** cognitive complexity ≤ 20, parameters ≤ 7, nested
   ternary, duplication, dependency cycles, dead code, build invariants, as DR 048 §3 sets them.
   - Settled later, on 2026-11-17 in the DYD-1145 co-think
     ([DYD-971](https://linear.app/bodnar-balazs/issue/DYD-971), comment b4b2aa41): duplication,
     dependency cycles and dead code are linter work. "So in short I'd say that it is settled, it's
     not dytest's concern." G3 stays dydo's rule; the 4.0.0 default gate configuration delivers
     those three through linters wired through dydo's configuration, not through dytest.
4. **Mutation is the test-quality gate (G4):** no surviving mutant in changed code at the final
   candidate.
   - Equivalent mutants are approved one at a time, with a reason, never by a threshold.
   - Until DYTEST Mutation lands, the gate reports mutation as "unavailable", which never counts as
     a pass. Until then the red check (DR 067, T3) plus review against the spec carry test quality.
   - The mechanism (tools, budget, scheduling) is
     [DYD-826](https://linear.app/bodnar-balazs/issue/DYD-826)'s.
5. **Changed files only, at every stage, the landing included (G5).** Every static gate checks
   changed files only. At the landing, "changed" means the Project's diff. The whole-tree run is a
   report. His reasoning: "I like the idea of not having to wait days for new rule or constraint to
   be properly adapted (because when we introduced the coverage gate it was literally a marathon to
   write that many tests to keep up with it and then all unrelated failures meant failures for the
   ticket so there was an awkward transitionary period where that rule was overruled)… it will
   encourage the 'gardening' and eventually all touched files will conform."
   - **Reversal.** This revises his earlier answer, "changed at the ticket,
     whole tree at the landing". The whole tree is no longer gated at the landing.
6. **dytest supports what dydo needs (G6).** dytest drops the coverage thresholds as gates (floors
   and HCRAP). It keeps coverage measurement, for rule 1's report and for the mutation gate's
   "uncovered mutant" check. "Dytest should support what dydo needs and not necessarily more (dytest
   is still standalone and useable without dydo)." And: "we can dogfood the ideas of dydo 4.0.0
   where we can." The removal is a DYTEST-side ticket (E2). Until it lands, DYTEST runs with the
   floors off in its configuration.
   - **Reversal.** This reverses his 2026-11-12 "dytest must keep supporting coverage gates".
7. **DYTEST adopts this policy now, as configuration (D1).** The coverage and HCRAP debt behind
   [DYD-1066](https://linear.app/bodnar-balazs/issue/DYD-1066) disappears: "funnily enough yes.
   These things still left disappear. And we focus on more important matters." Under rule 5, the 50
   cognitive callables become report-only, fixed when touched. DYD-1091 to DYD-1098 are cut down to
   their cognitive items, or closed.
8. **Numbers are configuration; doctrine is the skills (D2).** The default configuration for an
   adopting project: the statics, the 5k token limit with the nudge (DR 069), the mutation gate on
   changed code, and coverage as a report. Each project can change every number and keeps its own
   ignore file. The doctrine (DR 067's T1-T8) ships in the skills, and an adopting project changes
   it in its own copy of dydo (E3).

## Consequences

- **Hard to reverse:** every adopting project's gates change (grilling G's DR test).
- **Surprising later:** "why no coverage gate?" Rule 1 and DR 067's T1 are the answer.
- **The trade-off:** until Mutation lands, the only gate on test quality is the red check.
- A new or tightened gate fails only the files a change touches. The rest of the tree shows in the
  whole-tree report and conforms as it is touched ("gardening").

---

## Supersedes and amends

Partially supersedes [DR 048](./048-one-level-static-gates-certainly-wrong-no-escape-hatch.md), which
stays `accepted` for the rest:

- **§3, the gate set.** The Coverage floor row, the HCRAP row and the HCRAP note go (rules 1, 2).
  The Tests row is superseded: DR 067's tag lint replaced its "every non-trivial module has a test
  file", and mutation now gates test quality (rule 4). The row's "all pass" is an open question
  (below). §3's other rows and notes stand (rule 3).
- **§4.** Mutation is no longer a per-project threshold: no surviving mutant in changed code,
  equivalent mutants approved one at a time, never by a threshold (rule 4).
- **§2, amended.** Every module is still held to the one set, but the gate checks it only on
  changed files, at every stage (rule 5).
- **The 2026-09-17, 2026-11-04 and 2026-11-05 amendments** scope the coverage thresholds (line,
  branch and HCRAP), which are no longer gates (rules 1, 2, 6). Grilling G does not decide what
  becomes of their measurement rules.

**Open, not decided here.** On 2026-11-17 Balazs questioned §2's "dydo owns the rules, not the
runners. Each project keeps its own `gap_check.py`…": "I'm really not sure about the other projects
keeping gap_check.py. And by not sure I mean I really don't know." Whether that line is superseded
goes to him as a DR question (DYD-971, comment b4b2aa41). Until he answers, §2's line stands.

Grilling G does not restate §3's Tests row's "all pass", and none of rules G1-G6 addresses it. What
becomes of it goes to him beside the `gap_check.py` question
([DYD-1174](https://linear.app/bodnar-balazs/issue/DYD-1174)).

## Amendment 2026-11-18 - the runner and selected tests

**Status: accepted.** Approved by Balazs in
[DYD-1195 DECIDED, envoy 1](https://linear.app/bodnar-balazs/issue/DYD-1195#comment-aaeeddcc-5abd-4668-ae36-f3b7deab6e31),
verbatim: "I'd say yes, but it should be renamed to code_check.py and it should be wired the same way into dydo like dytest which gets piped by "dydo test". Code_check.py should pipe into "dydo code-check". And the config inside the dydo settings.json or equivalent determines what actually gets run when that is invoked so it's basically a plug-in."

DR 048 §2's project-owned runner stands, renamed from `gap_check.py` to `code_check.py`.
`dydo code-check` invokes it as `dydo test` invokes DYTEST. The project's dydo settings
(`settings.json` or equivalent) determine what runs; the runner is a plug-in.

**Status: accepted.** The Tests row's remaining question was approved in
[DYD-1195 Q10 DECIDED, envoy 2](https://linear.app/bodnar-balazs/issue/DYD-1195#comment-2546c840-53a6-436a-aade-873052d14c89).
His answer covering Q10, verbatim: "16. a. 9. a, 13. a. 10. a, 11. a".
Q10 option (a) keeps **all selected tests pass** as a gate, under DR 048 §1's certainly-wrong bar.
This settles [DYD-1174](https://linear.app/bodnar-balazs/issue/DYD-1174); dropping coverage gates
does not drop the selected tests' pass requirement.

## Amendment 2026-12-09 - coverage is a metric

Balazs's ruling, relayed by the HRSI envoy on 2026-12-09 for
[DYD-2355](https://linear.app/bodnar-balazs/issue/DYD-2355):

> Coverage is a metric, not a gate. A gate decides pass or fail, and coverage no longer does that,
> so calling it a "coverage gate" is now misleading. His words: "In 4.0.0 we won't have that."
> Files a coverage tool can't measure (CSS, HTML, icons, JSON data) are not a problem either: being
> invisible to the tool is fine, and they don't count as failures.

G1 dropped the floors but left a coverage run able to fail on what it measured: the retained
cognitive and parameter checks it repeated, unmeasurable files, inventory gaps, and platform
unions that required two passing reports. After this amendment nothing about coverage passes or
fails a run. The 2026-09-17, 2026-11-04 and 2026-11-05 amendments' measurement rules, which
Supersedes and amends left undecided, place a report, never a gate
([DR 048's 2026-12-09 amendment](./048-one-level-static-gates-certainly-wrong-no-escape-hatch.md#amendment-2026-12-09---coverage-is-a-metric)).
G4's uncovered-mutant check still reads coverage measurement; that is the mutation gate's, not
coverage's.

The coordinator decided the following on
[DYD-2358](https://linear.app/bodnar-balazs/issue/DYD-2358) on 2026-12-09. Balazs may overrule any
of them:

1. The facade verb is `report coverage`. `gate coverage` stays a deprecated alias through 4.0.0.
   `gate static` and `gate mutation` are unchanged.
2. A coverage run exits 1 only when its own tests fail and exits 2 only when no report is
   produced. Unreached lines, unmeasurable files, inventory gaps and modules without points are
   notes, exit 0. The cognitive and parameter checks it repeated are dropped from it; `gate static`
   keeps them.
3. The manual Coverage workflow's union jobs keep the same-commit check and combine both platforms.
   A missing, partial or gapped report is a note. Only failed tests turn a job red.
4. The adopter note goes in a ticket-level changelog entry, and the release captain carries it into
   4.0.0's Upgrade steps.

## Amendment 2026-12-26 - mutation testing is a tool

Asked on 26 December whether mutation testing becomes optional after 4.0.0, Balazs answered "yes"
([DYD-4786](https://linear.app/bodnar-balazs/issue/DYD-4786#comment-f3dd8f65-85c9-40e7-b593-8362c4cf353f)).

This replaces rule 4, which the 4.0.0 spec had already narrowed to a check at the landing (its T12),
and the mutation gate in rules 6 and 8. No stage, landing or default
configuration requires a mutation run, and no survivor holds a change. Whoever wants to know how
well the tests notice faults runs a campaign. Its survivors are hypotheses for a reviewer. A fault
one of them reveals is a Bug like any other. An equivalent mutant is still approved one at a time,
with a reason. Test quality rests on the red check (DR 067, T3) and review against the spec.

The ruling covers both dydo itself and the skills it ships to other projects. How the tool is used well
stays open ([DYD-4839](https://linear.app/bodnar-balazs/issue/DYD-4839)).

`gate mutation` stays the name of the runner's command.

## Related

- [DR 048 - One-Level Static Gates](./048-one-level-static-gates-certainly-wrong-no-escape-hatch.md)
- [DR 067 - What Tests Are For](./067-what-tests-are-for.md)
- [DYD-971](https://linear.app/bodnar-balazs/issue/DYD-971) - Grilling G
