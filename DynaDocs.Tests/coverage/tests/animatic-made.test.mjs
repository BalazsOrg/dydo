import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { test } from "node:test";
import { fixture, stopped, succeeds } from "./animatic-fixture.mjs";
import { earlier } from "./animatic-record.mjs";

const env = { SYNTH_OK: "1", WPS: "20", EXPECT_FRAMES: "39" };
const outputs = ["animatic.mp4", "sheet.png", "build/01.png", "build/frames.json", "build/timeline.json"];
const build = (f, ...flags) => f.run("build", ["--target", "0", ...flags], env);
const records = (f, dir = "build/made/") => fs.readdirSync(f.file(dir)).map(name => JSON.parse(f.read(dir + name)));

function project(t, extra = "") {
  const f = fixture(t);
  f.put("art.png", "art");
  f.put("story.json", JSON.stringify([{ image: "art.png", say: "Hello" }]));
  f.put("tools.mjs", f.read("tools.mjs") + extra + "\nsyncBuiltinESMExports();");
  return f;
}

// Job: contract: animatic/SKILL.md, a refusal names every file in the way before any voice or frame work.
test("files no build made stop the build at once, all in one message", t => {
  const f = project(t);
  for (const name of outputs) f.put(name, "mine " + name);
  const before = fs.readdirSync(f.file("."), { recursive: true }).sort();
  const result = build(f);
  stopped(result, /^animatic: Files in the way\./m);
  for (const name of outputs) {
    assert.ok(result.output.includes("  " + f.file(name) + "\n"), name);
    assert.equal(f.read(name), "mine " + name);
  }
  assert.match(result.output, /Move them, or put this animatic elsewhere with --to <folder>/);
  assert.deepEqual(fs.readdirSync(f.file("."), { recursive: true }).sort(), before);
});

// Job: contract: animatic/SKILL.md, one new folder is the way out for every output, on this build and the next.
test("--to builds beside files that are in the way, and rebuilds there", t => {
  const f = project(t);
  for (const name of outputs) f.put(name, "mine " + name);
  succeeds(build(f, "--to", "next"), /no warnings/);
  succeeds(build(f, "--to", "next"), /voiced 0 lines \(1 cached\)\nrendered 0 frames \(1 unchanged\)|rendered 0 frames \(1 unchanged\)\nvoiced 0 lines \(1 cached\)/);
  for (const name of outputs) {
    assert.equal(f.read(name), "mine " + name);
    assert.ok(fs.existsSync(f.file("next/" + name)), name);
  }
});

// Job: contract: animatic/SKILL.md, a build replaces what an earlier one made, unless it changed since.
test("a rebuild replaces its own files until one of them is edited", t => {
  const f = project(t);
  for (const say of ["Hello", "Hello again", "And again"]) {
    f.put("story.json", JSON.stringify([{ image: "art.png", say }]));
    succeeds(build(f), /no warnings/);
    assert.equal(records(f).length, 1);
  }
  f.put("sheet.png", "drawn over");
  const result = build(f);
  stopped(result, /in the way/);
  assert.deepEqual(result.output.match(/^ {2}.*$/gm), ["  " + f.file("sheet.png")]);
  fs.renameSync(f.file("sheet.png"), f.file("kept.png"));
  succeeds(build(f), /no warnings/);
  assert.equal(f.read("kept.png"), "drawn over");
});

// Job: contract: animatic/SKILL.md, only a readable record of this storyboard counts.
for (const [label, change] of [
  ["missing", (f, name) => fs.rmSync(f.file(name))],
  ["damaged", (f, name) => f.put(name, f.read(name).slice(0, -20))],
  ["empty", (f, name) => f.put(name, "null")],
  ["another storyboard's", (f, name) => f.put(name, f.read(name).replace("story.json", "other.json"))],
]) {
  test("a record that is " + label + " counts as none", t => {
    const f = project(t);
    succeeds(build(f), /no warnings/);
    const movie = f.read("animatic.mp4");
    change(f, "build/made/" + fs.readdirSync(f.file("build/made"))[0]);
    const result = build(f);
    stopped(result, /in the way/);
    assert.equal(result.output.match(/^ {2}.*$/gm).length, outputs.length);
    assert.equal(f.read("animatic.mp4"), movie);
  });
}

// Job: trap: DYD-3945, a file that arrived or changed while the build ran was replaced.
for (const [label, name] of [["arrives at", "animatic.mp4"], ["changes at", "sheet.png"]]) {
  test("a file that " + label + " an output's path during the build is kept", t => {
    const f = project(t, `
      const start = child.spawn;
      child.spawn = (cmd, args, options) => {
        if (args.includes("-nostats")) fs.writeFileSync(process.env.ARRIVE, "mine");
        return start(cmd, args, options);
      };`);
    f.put("sheet.png", "from an earlier build");
    earlier(f, "sheet.png");
    const result = f.run("build", ["--target", "0"], { ...env, ARRIVE: name });
    stopped(result, /in the way/);
    assert.equal(f.read(name), "mine");
    for (const other of outputs.filter(output => output !== name && output !== "sheet.png")) assert.ok(!fs.existsSync(f.file(other)), other);
  });
}

// Job: contract: DYD-3862, two builds at once leave records a later build can use.
test("two builds of one storyboard at once leave usable records", t => {
  const f = project(t, `
    const write = fs.writeFileSync;
    fs.writeFileSync = (file, ...rest) => {
      if (typeof file === "string" && path.basename(path.dirname(file)) === "made" && process.env.OUTER) {
        const other = child.nested([process.argv[1], "build", "story.json", "--target", "0", "--engine", "kokoro", "--voice", "af_heart"]);
        write("nested", other.stdout + other.stderr);
      }
      return write(file, ...rest);
    };`);
  f.put("tools.mjs", f.read("tools.mjs").replace("    child.spawnSync = (command", `    const real = child.spawnSync;
    child.nested = args => real(process.execPath, ["--import", "./tools.mjs", ...args], { encoding: "utf8", env: { ...process.env, OUTER: "" } });
    child.spawnSync = (command`));
  const outer = f.run("build", ["--target", "0"], { ...env, OUTER: "1" });
  assert.match(f.read("nested"), /no warnings/);
  stopped(outer, /Output changed/);
  assert.equal(records(f).length, 2);
  for (let n = 0; n < 2; n++) succeeds(build(f), /no warnings/);
  assert.equal(records(f).length, 1);
});

// Job: trap: DYD-3862, records that disagree after two builds at once made a later build refuse its own cached frame.
test("a rebuild carries on the record that matches the file", t => {
  const f = project(t);
  succeeds(build(f), /no warnings/);
  const right = f.read("build/made/" + fs.readdirSync(f.file("build/made"))[0]);
  fs.rmSync(f.file("build/made"), { recursive: true });
  const wrong = JSON.parse(right);
  wrong.files["01.png"] = "0".repeat(64);
  f.put("build/made/a.json", JSON.stringify(wrong));
  f.put("build/made/b.json", right);
  f.put("build/made/c.json", JSON.stringify(wrong));
  for (let n = 0; n < 2; n++) succeeds(build(f), /rendered 0 frames \(1 unchanged\)/);
  assert.equal(records(f).length, 1);
});

// Job: trap: DYD-3977, an output on a drive that does not exist failed with a full call stack.
test("an output on a missing drive names the drive", t => {
  const f = project(t, `
    const look = fs.lstatSync;
    const root = path.parse(process.cwd()).root;
    fs.lstatSync = (file, options) => String(file) === root || String(file).startsWith(root + "unplugged") ? undefined : look(file, options);`);
  const root = path.parse(f.file(".")).root;
  stopped(build(f, "-o", root + "unplugged" + path.sep + "movie.mp4"), /^animatic: Unavailable drive or folder: /m);
});
