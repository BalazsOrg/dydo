import assert from "node:assert/strict";
import { test } from "node:test";
import { inspect } from "node:util";
import { checkView } from "../frontends/view.ts";
import type { Bug, CheckResult, Graph, Rule, Spec, State, TraceState, Vars, View } from "../ir.ts";
import { pathGraph } from "../passes/paths.ts";
import { compile } from "../pipeline.ts";

type Route = [Rule, number[]];

const DOUBT = "These paths do not show whether each state on them keeps every rule";
const byCount: View = { state: ({ x }) => `Count ${x}` };
const oddOrEven: View = { state: ({ x }) => (Number(x) % 2 ? "Odd" : `Count ${x}`) };

function grouped(groups: Record<string, number[]>): View {
  return { state: ({ x }) => Object.keys(groups).find((name) => groups[name].includes(Number(x))) ?? `Count ${x}` };
}

function countedTo(ends: [Rule, number][], view: View, written: Spec["written"] = []) {
  return routed(ends.map(([rule, end]) => [rule, Array.from({ length: end + 1 }, (_, x) => x)]), view, { written });
}

function stepNotes(sequence: string[], step: View["step"] = () => "Sync") {
  const graph: Graph = { states: new Map(), steps: [] };
  for (const [i, bits] of sequence.entries()) {
    const [a, b, c] = [...bits];
    graph.states.set(String(i), { vars: { a, b, c, i } as unknown as Vars, start: i === 0, breaks: [] });
    if (i) graph.steps.push({ from: String(i - 1), to: String(i), action: `Move${i}` });
  }
  const { report } = told({ graph, paths: undefined }, { state: ({ a, b, c }) => ({ A: `a${a}`, B: `b${b}`, C: `c${c}` }), step });
  return report.split("\n").filter((line) => line.startsWith("The step "));
}

function holdsInEach(routes: Route[], models: Set<string>[], names: string) {
  const { marks, mixed, doubt } = routed(routes, { state: ({ x }) => `Group ${names[Number(x)]}` });
  const drawn = [...new Set(routes.flatMap(([, route]) => route))];
  const where = `${JSON.stringify(routes)} grouped ${names}: ${mixed}`;
  const hidden: string[] = [];
  for (const [{ name }, route] of routes) {
    const group = names[route.at(-1)!];
    const members = drawn.filter((x) => names[x] === group);
    hidden.push(...drawn.filter((x) => !members.includes(x)).map((x) => name + x));
    const onePasses = models.every((broken) => members.some((x) => !broken.has(name + x)));
    const some = /Breaks (.*?) in some cases/.exec(mixed ?? "")?.[1].split(" or ") ?? [];
    if (marks[`Group ${group}`] === "mayBreak") assert.equal(some.includes(name), onePasses, `${where}, ${name}`);
  }
  assert.equal(doubt, models.some((broken) => hidden.some((each) => broken.has(each))), `${where}, doubt`);
}

function routed(routes: Route[], view: View, more: { written?: Spec["written"]; loop?: number[]; distinct?: number } = {}) {
  const drawn = pathGraph(["x"]);
  const trace = (route: number[]) => route.map((x, at) => ({ action: at ? "Count" : "Init", vars: { x } }) as unknown as TraceState);
  const paths: Bug[] = routes.map(([rule, route]) => drawn.bug(rule, trace(route)));
  const bug = more.loop && drawn.lasso({ seq: trace(more.loop), loop: more.loop.length - 1 });
  return told({
    graph: drawn.graph, paths,
    properties: bug ? [{ rule: { kind: "property", name: "Settles" }, outcome: "broken", messages: [], bug, initialOnly: false }] : [],
  }, view, more.written, more.distinct);
}

function told(result: Pick<CheckResult, "graph" | "paths"> & Partial<CheckResult>, view: View, written: Spec["written"] = [], distinct = 502) {
  const { report, files } = compile(
    {
      spec: { module: "Test", variables: [], invariants: [], properties: [], deadlock: false, written, folder: "" },
      rules: [], properties: [], exit: 1, stop: undefined, drawing: undefined, messages: [],
      states: { distinct, initial: 1, complete: true, cut: false },
      ...result,
    },
    checkView(view, inspect),
  );
  const chart = [...(files.get("chart.mmd") ?? [])].join("");
  const label = new Map([...chart.matchAll(/^\s*(s\d+|lg\d+): (.*)$/gm)].map(([, id, text]) => [id, text]));
  const marks: Record<string, string> = {};
  for (const [, id, mark] of chart.matchAll(/^ {2}class (\S+) (breaks|mayBreak)$/gm)) marks[label.get(id) ?? id] = mark;
  const mixed = Object.keys(marks).find((text) => text.startsWith("Breaks ") && marks[text] === "mayBreak");
  return { report, marks, mixed, doubt: report.includes(DOUBT) };
}

function modelsByPaths() {
  const graphs = [[[1], [2], [3], []], [[1, 2], [3], [3], []], [[1, 2], [3], [], []], [[1, 2, 3], [], [], []], [[1, 2], [], [3], []], [[1], [2, 3], [], []]];
  const breaks = ["A0", "A1", "A2", "A3", "B0", "B1", "B2", "B3"];
  const byPaths = new Map<string, { routes: Route[]; broken: Set<string>[] }>();
  for (const next of graphs.flatMap((graph) => [graph, graph.map((steps) => [...steps].reverse())]))
    for (let bits = 1; bits < 256; bits++) {
      const broken = new Set(breaks.filter((_, k) => bits & (1 << k)));
      const first = firstBreak(next, broken, ["A", "B"])!;
      const second = firstBreak(next, broken, [first[0].name === "A" ? "B" : "A"]);
      const routes = [first, ...(second ? [second] : [])].sort(([a], [b]) => (a.name < b.name ? -1 : 1));
      const same = byPaths.get(JSON.stringify(routes)) ?? { routes, broken: [] };
      byPaths.set(JSON.stringify(routes), same);
      same.broken.push(broken);
    }
  return byPaths.values();
}

function firstBreak(next: number[][], broken: Set<string>, rules: string[]): Route | undefined {
  const routes = [[0]];
  const generated = new Set([0]);
  for (const route of routes) {
    const rule = rules.find((name) => broken.has(name + route.at(-1)));
    if (rule) return [invariant(rule), route];
    for (const to of next[route.at(-1)!].filter((x) => !generated.has(x))) {
      generated.add(to);
      routes.push([...route, to]);
    }
  }
  return undefined;
}

function invariant(name: string): Rule {
  return { kind: "invariant", name };
}

test("trap: DYD-5080, a chart of bug paths said of a rule that breaks in every odd state that it breaks in some cases. | a group with a break and no state known to pass is told as at least one case", () => {
  const { marks, report, doubt } = countedTo([[invariant("Even"), 1], [invariant("BelowFour"), 4]], oddOrEven);
  assert.deepEqual(marks, {
    Odd: "mayBreak", "Count 4": "breaks", "Breaks BelowFour": "breaks", "Breaks Even in at least one case": "mayBreak",
  });
  assert.ok(doubt);
  assert.match(report, /^## Even breaks\nThe shortest path has 1 step:\n0\. Count 0\n1\. Count: Odd$/m);
  assert.match(report, /^## BelowFour breaks\nThe shortest path has 4 steps:$/m);
});

test("trap: DYD-5137, a second bug path took the proven mixed meaning from a group on the first. | a group with a break and a state that passed stays in some cases beside any other path", () => {
  const ends: [Rule, number][] = [[invariant("BelowTwo"), 2], [invariant("BelowFour"), 4]];
  assert.equal(countedTo(ends, grouped({ Pair: [1, 2] })).mixed, "Breaks BelowTwo in some cases");
  assert.equal(countedTo(ends, grouped({ Late: [2, 3] })).mixed, "Breaks BelowTwo in at least one case");
  assert.equal(
    countedTo([[invariant("A_"), 1], [invariant("BelowThree"), 3]], grouped({ One: [1, 2], Two: [0, 3] })).mixed,
    "Breaks BelowThree in some cases, or A#95; in at least one case",
  );
});

test("trap: DYD-5137, the report warned of states that TLC had judged and passed. | the doubt is told only where a state's rule is not known and not marked", () => {
  assert.equal(countedTo([[invariant("BelowTwo"), 2], [invariant("NotTwo"), 2]], byCount).doubt, false);
  assert.equal(countedTo([[invariant("BelowTwo"), 2]], byCount).doubt, false);
  assert.equal(countedTo([[invariant("BelowTwo"), 2], [invariant("BelowThree"), 3]], byCount).doubt, true);
  assert.equal(countedTo([[invariant("BelowTwo"), 2], [invariant("BelowThree"), 3]], grouped({ Late: [2, 3] })).doubt, false);
  const loop = [0, 1, 2, 3];
  assert.equal(routed([[invariant("Even"), [0, 1]]], byCount, { loop }).doubt, true);
  assert.equal(routed([[invariant("BelowFive"), [0, 1, 2, 3, 4, 5]]], byCount, { loop }).doubt, false);
});

test("edge: a state with a step is no deadlock, however far it lies. | a deadlock's path leaves no doubt about a longer path", () => {
  const deadlock: Rule = { kind: "deadlock", name: "NoDeadlock" };
  const routes: Route[] = [[deadlock, [0, 9]], [invariant("BelowFour"), [0, 1, 2, 3, 4]], [invariant("NotFour"), [0, 1, 2, 3, 4]]];
  assert.equal(routed(routes, grouped({ Far: [3, 9] })).mixed, "Breaks NoDeadlock in some cases");
});

test("trap: DYD-5140, a state on another rule's shorter path counted as judged for deadlock, though TLC never explored it there. | only a step seen out of a state shows that it is no deadlock", () => {
  const deadlock: Rule = { kind: "deadlock", name: "NoDeadlock" };
  const routes: Route[] = [[deadlock, [0, 2, 3]]];
  for (const key of ["ACTION_CONSTRAINT", "CONSTRAINT", undefined]) {
    const more = { loop: [0, 1], written: key ? [{ key, line: 1, tokens: ["Allowed"] }] : [] };
    assert.equal(routed(routes, grouped({ End: [1, 3] }), more).mixed, "Breaks NoDeadlock in at least one case", key);
    assert.equal(routed(routes, byCount, more).doubt, true, key);
    assert.equal(routed(routes, grouped({ End: [2, 3] }), more).mixed, "Breaks NoDeadlock in some cases", key);
  }
});

test("edge: a constraint can cut a shorter way that another rule's path took. | under a constraint only an invariant's own path shows what passed", () => {
  const routes: Route[] = [[invariant("Left"), [0, 1, 2]], [invariant("Right"), [0, 3, 4]]];
  for (const key of ["ACTION_CONSTRAINT", "CONSTRAINT"]) {
    const written = [{ key, line: 1, tokens: ["Allowed"] }];
    assert.equal(routed(routes, grouped({ Sides: [2, 3] }), { written }).mixed, "Breaks Left in at least one case", key);
    assert.equal(routed(routes, grouped({ Own: [1, 2] }), { written }).mixed, "Breaks Left in some cases", key);
  }
});

test("edge: under VIEW and SYMMETRY TLC prints a state that stands for the one it judged. | no printed state is told as passed", () => {
  for (const key of ["VIEW", "SYMMETRY"])
    assert.equal(
      countedTo([[invariant("BelowTwo"), 2]], grouped({ Pair: [1, 2] }), [{ key, line: 1, tokens: ["v"] }]).mixed,
      "Breaks BelowTwo in at least one case",
    );
});

test("edge: a rerun that reached its bound may have left near states out. | only a rule's own path then shows what passed", () => {
  const routes: Route[] = [[invariant("Left"), [0, 1, 2]], [invariant("Right"), [0, 3, 4]]];
  assert.equal(routed(routes, grouped({ Sides: [2, 3] })).mixed, "Breaks Left in some cases");
  assert.equal(routed(routes, grouped({ Sides: [2, 3] }), { distinct: 100_000 }).mixed, "Breaks Left in at least one case");
  assert.equal(routed(routes, grouped({ Own: [1, 2] }), { distinct: 100_000 }).mixed, "Breaks Left in some cases");
});

test("edge: a loop can come back late to a state that lies near the start. | the shortest way to a state counts", () => {
  const routes: Route[] = [[invariant("Near"), [0, 1]], [invariant("Far"), [0, 8, 9, 10]]];
  const { mixed } = routed(routes, grouped({ Both: [1, 10] }), { loop: [0, 8, 9, 7, 6, 1] });
  assert.equal(mixed, "Breaks Far in some cases, or Near in at least one case");
});

test("contract: SKILL.md, Read the report: a full chart knows every state. | its marks and its report stay as they were", () => {
  const breaks = new Map([[1, "Even"], [3, "Even"], [4, "BelowFour"]]);
  const states = new Map<string, State>();
  for (const x of [0, 1, 2, 3, 4]) {
    const name = breaks.get(x);
    states.set(String(x), { vars: { x } as unknown as Vars, start: x === 0, breaks: name ? [invariant(name)] : [] });
  }
  const graph: Graph = { states, steps: [1, 2, 3, 4].map((x) => ({ from: String(x - 1), to: String(x), action: "Count" })) };
  const all = told({ graph, paths: undefined }, oddOrEven);
  const mixed = told({ graph, paths: undefined }, grouped({ Low: [0, 1], High: [2, 3, 4] }));
  assert.equal(all.marks.Odd, "breaks");
  assert.equal(mixed.mixed, "Breaks BelowFour or Even in some cases");
  assert.ok(!all.doubt && !mixed.doubt);
});

test("invariant: a chart of bug paths claims just what holds in every model with those paths. | each sentence is held against all models of four states and two rules", () => {
  const groups = ["0000", "0001", "0011", "0101", "0110", "0111", "0012", "0112", "0122", "0102", "0120", "0121", "0123"];
  let compared = 0;
  for (const { routes, broken } of modelsByPaths())
    for (const names of groups) {
      holdsInEach(routes, broken, names);
      compared++;
    }
  assert.ok(compared > 200, `${compared} charts compared`);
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

test("trap: DYD-5138, a step was said to change both regions while the report's own path showed it changing neither. | the note says that a step can change no region", () => {
  assert.deepEqual(stepNotes(["000", "000", "110"]), [
    "The step Sync can change A and B at the same time. It can also change no region.",
  ]);
  assert.deepEqual(stepNotes(["000", "000", "110", "111", "011"]), [
    "The step Sync can change A and B at the same time. It can also change just A, just C or no region.",
  ]);
  assert.deepEqual(stepNotes(["000", "100", "110", "110"]), ["The step Sync changes at most one of A and B at a time."]);
});

test("trap: DYD-5138, a step seen only on the bug paths was told as if the whole model had been seen. | on a chart of bug paths a step's note speaks of these paths", () => {
  const { report } = countedTo([[invariant("Safe"), 2]], { state: ({ x }) => ({ A: `a${Number(x) > 1}`, B: `b${Number(x) > 1}` }) });
  assert.match(report, /^On these paths, the step Count can change A and B at the same time\. It can also change no region\.$/m);
});

test("contract: a step that never changes one region alone, or never two together, keeps its plain sentence. | both plain notes stay as they were", () => {
  assert.deepEqual(stepNotes(["000", "110", "121", "221"], (action) => action), [
    "The step Move1 changes A and B at the same time.", "The step Move2 changes B and C at the same time.",
  ]);
  assert.deepEqual(stepNotes(["000", "100", "110"]), ["The step Sync changes only one of A and B at a time."]);
});
