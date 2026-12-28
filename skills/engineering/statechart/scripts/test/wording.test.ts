import assert from "node:assert/strict";
import { test } from "node:test";
import { inspect } from "node:util";
import { checkView } from "../frontends/view.ts";
import type { Bug, CheckResult, Graph, Rule, State, TraceState, Vars, View } from "../ir.ts";
import { pathGraph } from "../passes/paths.ts";
import { compile } from "../pipeline.ts";

const EVEN: Rule = { kind: "invariant", name: "Even" };
const BELOW_FOUR: Rule = { kind: "invariant", name: "BelowFour" };
const SETTLES: Rule = { kind: "property", name: "Settles" };

function pathsOnly(ends: [Rule, number][], view: View) {
  const drawn = pathGraph(["x"]);
  const paths: Bug[] = ends.map(([rule, end]) => drawn.bug(rule, countTo(end)));
  return told({ graph: drawn.graph, paths }, view);
}

const countTo = (end: number): TraceState[] =>
  Array.from({ length: end + 1 }, (_, x) => ({ action: x ? "Count" : "Init", vars: { x } }) as TraceState);

function stepNotes(sequence: string[], step: View["step"] = () => "Sync") {
  const graph: Graph = { states: new Map(), steps: [] };
  for (const [i, id] of sequence.entries()) {
    const [a, b, c] = [...id];
    graph.states.set(id, { vars: { a, b, c } as unknown as Vars, start: i === 0, breaks: [] });
    if (i) graph.steps.push({ from: sequence[i - 1], to: id, action: `Move${i}` });
  }
  const { report } = told({ graph, paths: undefined }, { state: ({ a, b, c }) => ({ A: `a${a}`, B: `b${b}`, C: `c${c}` }), step });
  return report.split("\n").filter((line) => line.startsWith("The step "));
}

function told(result: Pick<CheckResult, "graph" | "paths"> & Partial<CheckResult>, view: View) {
  const { report, files } = compile(
    {
      spec: { module: "Test", variables: [], invariants: [], properties: [], deadlock: false, written: [], folder: "" },
      rules: [], properties: [], exit: 1, stop: undefined, drawing: undefined, messages: [],
      states: { distinct: 502, initial: 1, complete: true, cut: false },
      ...result,
    },
    checkView(view, inspect),
  );
  const chart = [...(files.get("chart.mmd") ?? [])].join("");
  const label = new Map([...chart.matchAll(/^\s*(s\d+|lg\d+): (.*)$/gm)].map(([, id, text]) => [id, text]));
  const marks: Record<string, string> = {};
  for (const [, id, mark] of chart.matchAll(/^ {2}class (\S+) (breaks|mayBreak)$/gm)) marks[label.get(id) ?? id] = mark;
  return { report, marks };
}

const UNMARKED = "The other states on these paths can break a rule too.";
const oddOrEven: View = { state: ({ x }) => (Number(x) % 2 ? "Odd" : `Count ${x}`) };

test("trap: DYD-5080, a chart of bug paths said of a rule that breaks in every odd state that it breaks in some cases. | a group with one known break is told as at least one case", () => {
  const { marks, report } = pathsOnly([[EVEN, 1], [BELOW_FOUR, 4]], oddOrEven);
  assert.deepEqual(marks, {
    Odd: "mayBreak", "Count 4": "breaks", "Breaks BelowFour": "breaks", "Breaks Even in at least one case": "mayBreak",
  });
  assert.match(report, /^## Even breaks\nThe shortest path has 1 step:\n0\. Count 0\n1\. Count: Odd$/m);
  assert.match(report, /^## BelowFour breaks\nThe shortest path has 4 steps:$/m);
});

test("trap: DYD-5080, a state on another rule's path carried no mark and nothing said that TLC had not judged it. | the report says that an unmarked state can break a rule", () => {
  const { marks, report } = pathsOnly([[EVEN, 1], [BELOW_FOUR, 4]], { state: ({ x }) => `Count ${x}` });
  assert.deepEqual(Object.keys(marks).filter((label) => label.startsWith("Count")), ["Count 1", "Count 4"]);
  assert.ok(report.includes(UNMARKED));
});

test("trap: DYD-5080, a loop's states can break a rule whose own path ends elsewhere. | a property's path beside a rule's counts as another path", () => {
  const drawn = pathGraph(["x"]);
  const paths = [drawn.bug(EVEN, countTo(1))];
  const bug = drawn.lasso({ seq: countTo(3), loop: 3 });
  const { marks, report } = told({
    graph: drawn.graph, paths,
    properties: [{ rule: SETTLES, outcome: "broken", messages: [], bug, initialOnly: false }],
  }, { state: ({ x }) => (Number(x) < 2 ? "Low" : "High") });
  assert.deepEqual(marks, { Low: "mayBreak", "Breaks Even in at least one case": "mayBreak" });
  assert.ok(report.includes(UNMARKED));
});

test("contract: SKILL.md, Read the report: mayBreak marks a group in which only some states break the rule. | one path alone, whose earlier states TLC passed, is still told as some cases", () => {
  const { marks, report } = pathsOnly([[BELOW_FOUR, 4]], { state: ({ x }) => (Number(x) < 3 ? "Low" : "High") });
  assert.deepEqual(marks, { High: "mayBreak", "Breaks BelowFour in some cases": "mayBreak" });
  assert.ok(!report.includes(UNMARKED));
});

test("contract: SKILL.md, Read the report: a full chart knows every state. | its marks and its report stay as they were", () => {
  const states = new Map<string, State>(
    [0, 1, 2, 3, 4].map((x) => [String(x), { vars: { x } as unknown as Vars, start: x === 0, breaks: x % 2 ? [EVEN] : x === 4 ? [BELOW_FOUR] : [] }]),
  );
  const graph: Graph = { states, steps: [1, 2, 3, 4].map((x) => ({ from: String(x - 1), to: String(x), action: "Count" })) };
  const all = told({ graph, paths: undefined }, oddOrEven);
  assert.equal(all.marks.Odd, "breaks");
  const mixed = told({ graph, paths: undefined }, { state: ({ x }) => (Number(x) < 2 ? "Low" : "High") });
  assert.ok(Object.keys(mixed.marks).some((label) => label.endsWith("in some cases")));
  assert.ok(!all.report.includes(UNMARKED) && !mixed.report.includes(UNMARKED));
});

test("trap: DYD-5082, a step that changes two regions together in one place was said to do so everywhere. | the note names the regions it can also change alone", () => {
  assert.deepEqual(stepNotes(["000", "010", "100", "110"]), [
    "The step Sync can change A and B at the same time. It can also change just B.",
  ]);
  assert.deepEqual(stepNotes(["000", "110", "111", "221"]), [
    "The step Sync can change A and B at the same time. It can also change just C.",
  ]);
  assert.deepEqual(stepNotes(["000", "110", "121", "221", "222"]), [
    "The step Sync can change A and B, or B and C, at the same time. It can also change just A or just C.",
  ]);
});

test("contract: a step that never changes one region alone, or never two together, keeps its plain sentence. | both plain notes stay as they were", () => {
  assert.deepEqual(stepNotes(["000", "110", "121", "221"], (action) => action), [
    "The step Move1 changes A and B at the same time.", "The step Move2 changes B and C at the same time.",
  ]);
  assert.deepEqual(stepNotes(["000", "100", "110"]), ["The step Sync changes only one of A and B at a time."]);
});
