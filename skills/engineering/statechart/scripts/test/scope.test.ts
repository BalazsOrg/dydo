import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { test } from "node:test";
import { skip as noTlc } from "./tlc.ts";

const MODEL = `---- MODULE Count ----
EXTENDS Naturals
VARIABLE x
Init == x = 0
Increment == x < 2 /\\ x' = x + 1
Reset == x > 0 /\\ x' = 0
Next == Increment \\/ Reset
Small == x < 3
Returns == []<>(x < 3)
====
`;
const NONE = "No rule was checked.";
const DEADLOCK = "Only the deadlock check ran.";
const NAME_ONE = "Name a rule under INVARIANT or PROPERTY in the config to check it.";

for (const [what, checks, scope, why] of [
  ["a config that names no rule and turns the deadlock check off", "CHECK_DEADLOCK FALSE", NONE,
    `The config names no INVARIANT or PROPERTY, and CHECK_DEADLOCK is FALSE. ${NAME_ONE}`],
  ["a config that names no rule", "", DEADLOCK, `The config names no INVARIANT or PROPERTY. ${NAME_ONE}`],
  ["a config with an invariant alone", "INVARIANT Small\nCHECK_DEADLOCK FALSE", undefined, undefined],
  ["a config with a property and the deadlock check", "PROPERTY Returns", undefined, undefined],
] as const)
  test(`trap: DYD-5245, a run that checked no rule read like a pass. | ${what} ${scope ? `says: ${scope}` : "says nothing of it"}`, { skip: noTlc }, (context) => {
    const root = fs.mkdtempSync(path.join(os.tmpdir(), "statechart-scope-"));
    context.after(() => fs.rmSync(root, { recursive: true, force: true }));
    fs.writeFileSync(path.join(root, "Count.tla"), MODEL);
    fs.writeFileSync(path.join(root, "Count.cfg"), `INIT Init\nNEXT Next\n${checks}\n`);
    const out = path.join(root, "out");

    const r = spawnSync(process.execPath, [path.join(import.meta.dirname, "../statechart.ts"), path.join(root, "Count.tla"), "--out", out],
      { encoding: "utf8", windowsHide: true });

    assert.equal(r.status, 0, r.stderr);
    const report = fs.readFileSync(path.join(out, "report.md"), "utf8");
    assert.deepEqual(report.split("\n").slice(2, scope ? 4 : 3),
      ["TLC reached 3 states and 4 steps. The chart draws 3 states and 4 arrows.", ...(scope ? [`${scope} ${why}`] : [])]);
    assert.equal(r.stdout, `${report}\nWrote ${out}\n${scope ? `${scope}\n` : ""}`);
    if (!scope) assert.doesNotMatch(report, /No rule was checked|Only the deadlock check ran/);
  });
