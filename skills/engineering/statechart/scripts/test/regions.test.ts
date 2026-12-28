import assert from "node:assert/strict";
import { once } from "node:events";
import { test } from "node:test";
import { inspect } from "node:util";
import { Worker } from "node:worker_threads";
import { checkView } from "../frontends/view.ts";
import type { CheckResult, Graph, Step, Vars, View } from "../ir.ts";
import { lasso } from "../passes/annotate.ts";
import { compile } from "../pipeline.ts";

const checkedModel = (graph: Graph, variables: string[]): CheckResult => ({
  spec: {
    module: "Test", variables, invariants: [], properties: [], deadlock: false, written: [], folder: "",
  },
  graph, paths: undefined, rules: [], properties: [], exit: 0, stop: undefined, drawing: undefined,
  states: { distinct: graph.states.size, initial: 1, complete: true, cut: false }, messages: [],
});

const compiled = (result: CheckResult, view: View) => {
  const { report, files } = compile(result, checkView(view, inspect));
  const chart: string[] = [];
  for (const part of files.get("chart.mmd") ?? []) chart.push(String(part));
  return { report, chart: chart.join("") };
};

const compileInSmallHeap = async (first: "start" | "sync") => {
  const worker = new Worker(
    `const { parentPort, workerData } = require("node:worker_threads");
    (async () => {
      const { compile } = await import(workerData.pipeline);
      const { checkView } = await import(workerData.view);
      const states = new Map();
      const steps = [];
      if (workerData.first === "sync") states.set("0", { vars: { v: 0 }, start: true, breaks: [] });
      for (let v = 11; v <= 20; v++) {
        states.set(String(v), { vars: { v }, start: workerData.first === "start", breaks: [] });
        if (workerData.first === "sync") steps.push({ from: "0", to: String(v), action: "Sync" });
        steps.push({ from: String(v), to: String(v), action: "Done" });
      }
      const spec = { module: "Test", variables: ["v"], invariants: [], properties: [], deadlock: false, written: [], folder: "" };
      const result = { spec, graph: { states, steps }, paths: undefined, rules: [], properties: [], exit: 0, stop: undefined,
        drawing: undefined, states: { distinct: states.size, initial: 1, complete: true, cut: false }, messages: [] };
      const state = ({ v }) => ({ R0: "v" + v, R1: "v" + v, R2: "v" + v, R3: "v" + v, R4: "v" + v, R5: "v" + v });
      parentPort.postMessage(compile(result, checkView({ state }, String)).report);
    })();`,
    {
      eval: true,
      workerData: {
        first,
        pipeline: new URL("../pipeline.ts", import.meta.url).href,
        view: new URL("../frontends/view.ts", import.meta.url).href,
      },
      resourceLimits: { maxOldGenerationSizeMb: 48 },
    },
  );
  const [report] = await once(worker, "message");
  await worker.terminate();
  return String(report);
};

for (const [first, reason] of [
  ["start", "The regions chart starts at R0 v11, R1 v11, R2 v11, R3 v11, R4 v11, R5 v12, where the model never starts."],
  ["sync", "The regions chart lets R0 v0, R1 v0, R2 v0, R3 v0, R4 v0, R5 v0 go to R0 v11, R1 v11, R2 v11, R3 v11, R4 v11, R5 v12 by Sync, which the model never does."],
] as const) {
  // Job: trap: DYD-5081. Six regions that show one version have 10^6 combinations and the model has ten.
  test(`regions that move together from the first ${first} are refused without building their product`, async () => {
    const report = await compileInSmallHeap(first);
    assert.ok(report.includes(`${reason} So the chart draws parent states in place of regions.`), report);
  });
}

// Job: trap: DYD-5081. A check that stops early must still reach the last possible start.
test("regions are refused when only their last start combination is not a start of the model", () => {
  const graph: Graph = { states: new Map(), steps: [{ from: "01", to: "11", action: "SetA" }] };
  for (const id of ["00", "01", "10", "11"])
    graph.states.set(id, { vars: { a: Number(id[0]), b: Number(id[1]) }, start: id !== "11", breaks: [] });
  const { report, chart } = compiled(checkedModel(graph, ["a", "b"]), {
    state: ({ a, b }) => ({ A: `a${a}`, B: `b${b}` }),
  });
  assert.match(report, /^The regions chart starts at A a1, B b1, where the model never starts\./m);
  assert.doesNotMatch(chart, /At the same time/);
});

// Job: trap: DYD-5090. One state has one combination, however many regions the view returns.
test("a one-state model keeps its regions chart when the view returns 4,096 regions", () => {
  const graph: Graph = { states: new Map(), steps: [{ from: "0", to: "0", action: "Done" }] };
  graph.states.set("0", { vars: { v: 0 }, start: true, breaks: [] });
  const regions: { [name: string]: string } = {};
  for (let r = 0; r < 4096; r++) regions[`R${r}`] = "v0";
  const { report, chart } = compiled(checkedModel(graph, ["v"]), { state: () => regions });
  assert.doesNotMatch(report, /in place of regions/);
  assert.match(chart, /At the same time/);
  assert.equal(chart.match(/: v0$/gm)?.length, 4096);
});

// x and l both show a0 b0, only x holds the key, and only x can finish. The loop is m, b, c, l.
function settles(...extra: Step[]) {
  const graph: Graph = { states: new Map(), steps: [] };
  for (const [id, a, b] of [
    ["x", 0, 0], ["m", 2, 0], ["b", 1, 0], ["c", 0, 1], ["l", 0, 0], ["d", 1, 1],
  ] as const)
    graph.states.set(id, { vars: { a, b, key: id === "x" }, start: id === "x", breaks: [] });
  const route: Step[] = [
    { from: "x", to: "m", action: "Go" },
    { from: "m", to: "b", action: "Dec" },
    { from: "b", to: "c", action: "Swap" },
    { from: "c", to: "l", action: "Clear" },
    { from: "l", to: "m", action: "Go" },
  ];
  graph.steps.push(
    ...route,
    { from: "x", to: "d", action: "Finish" },
    { from: "d", to: "d", action: "Done" },
    ...extra,
  );
  const varsOf = (id: string) => graph.states.get(id)!.vars;
  const seq = [{ action: "", vars: varsOf("x") }];
  for (const { action, to } of route) seq.push({ action, vars: varsOf(to) });
  const variables = ["a", "b", "key"];
  const bug = lasso(graph, { seq, loop: 1 }, variables);
  assert.ok(bug);
  const result = checkedModel(graph, variables);
  result.properties.push({
    rule: { kind: "property", name: "Settles" }, bug, outcome: "broken", messages: [], initialOnly: false,
  });
  return result;
}

const shows = {
  "A before B": ({ a, b }: Vars) => ({ A: `a${a}`, B: `b${b}` }),
  "B before A": ({ a, b }: Vars) => ({ B: `b${b}`, A: `a${a}` }),
  "one flat state": ({ a, b }: Vars) => `a${a} b${b}`,
  "the key": ({ a, b, key }: Vars) => ({ A: key ? `a${a} key` : `a${a}`, B: `b${b}` }),
};

for (const [shown, source] of [
  ["A before B", "A a0"],
  ["B before A", "B b0"],
  ["one flat state", "a0 b0"],
] as const)
  // Job: trap: DYD-5084. The loop shows a1 and it shows b1, but never the two together.
  test(`a joint exit that no loop state can take is refused in a view that shows ${shown}`, () => {
    assert.throws(() => compiled(settles(), { state: shows[shown] }), {
      message: `The chart draws the step Finish out of ${source}, but the Settles loop cannot take it there. Show in a label what stops it.`,
    });
  });

for (const [shown, extra] of [
  ["the key", []],
  ["A before B", [{ from: "l", to: "d", action: "Finish" }]],
  ["one flat state", [{ from: "l", to: "d", action: "Finish" }]],
] satisfies [keyof typeof shows, Step[]][])
  // Job: trap: DYD-5084. The twin: an exit the loop can take, or one drawn from outside it, stays.
  test(`a joint exit stays in a view that shows ${shown} when ${extra.length ? "a loop state can take it" : "it starts outside the loop"}`, () => {
    const { chart, report } = compiled(settles(...extra), { state: shows[shown] });
    assert.match(chart, /Finish/);
    assert.match(report, /^## Settles breaks$/m);
    assert.equal(chart.includes("At the same time"), shown !== "one flat state");
  });

// Job: trap: DYD-5084. Loop states with the right source, step or destination, but none with all three.
test("a loop exit needs one loop state that takes the same step to the same destination", () => {
  const result = settles(
    { from: "l", to: "z", action: "Finish" },
    { from: "l", to: "d", action: "Skip" },
    { from: "b", to: "d", action: "Finish" },
    { from: "z", to: "z", action: "Done" },
  );
  result.graph.states.set("z", { vars: { a: 2, b: 1, key: false }, start: false, breaks: [] });
  assert.throws(() => compiled(result, { state: shows["one flat state"] }), {
    message: /draws the step Finish out of a0 b0, but the Settles loop cannot take it there/,
  });
});
