import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { test } from "node:test";
import { fixture, stopped, succeeds } from "./animatic-fixture.mjs";
import { earlier, earlierSample } from "./animatic-record.mjs";

const env = { SYNTH_OK: "1", WPS: "20", EXPECT_FRAMES: "39" };
const outputs = ["animatic.mp4", "sheet.png", "build/01.png", "build/frames.json", "build/timeline.json"];
const build = (f, ...flags) => f.run("build", ["--target", "0", ...flags], env);
const buildOf = (f, STORY, ...flags) => f.run("build", ["--target", "0", ...flags], { ...env, STORY });
const records = (f, dir = "build/made/") => fs.readdirSync(f.file(dir)).map(name => JSON.parse(f.read(dir + name)));

function project(t, extra = "") {
  const f = fixture(t);
  f.put("art.png", "art");
  f.put("story.json", JSON.stringify([{ image: "art.png", say: "Hello" }]));
  f.put("tools.mjs", f.read("tools.mjs") + extra + "\nsyncBuiltinESMExports();");
  return f;
}

for (const [file, args] of [["sample.wav", []], ["voices/one.wav", ["-o", "voices/one.wav"]]]) {
  test("trap: DYD-4432, say silently replaced a recording before the user could compare voices. | say protects " + file + " before voicing", t => {
    const f = fixture(t);
    f.put(file, "my recording");
    const result = f.run("say", args);
    stopped(result, /-o/);
    assert.ok(result.output.includes(f.file(file)), result.output);
    assert.equal(f.read(file), "my recording");
  });
}

test("trap: DYD-4432, say must still replace an unchanged sample but keep edits made during synthesis. | say checks the sample again before publishing", t => {
  const f = project(t, `
    if (process.env.EDIT) {
      const start = child.spawn;
      child.spawn = (...args) => {
        fs.writeFileSync("sample.wav", "edited");
        return start(...args);
      };
    }`);
  const before = earlierSample(f);
  succeeds(f.run("say", [], { ...env, WPS: "40" }), /sample.wav/);
  assert.notDeepEqual(fs.readFileSync(f.file("sample.wav")), before);
  stopped(f.run("say", [], { ...env, EDIT: "1" }), /sample.wav/);
  assert.equal(f.read("sample.wav"), "edited");
});

test("contract: DYD-3992 points 1 and 2, a refusal names every file in the way before any voice or frame work, and no flag forces it. | files no build made stop the build at once, all in one message", t => {
  const f = project(t);
  for (const name of outputs) f.put(name, "mine " + name);
  const before = fs.readdirSync(f.file("."), { recursive: true }).sort();
  for (const flags of [[], ["--force"]]) {
    const result = build(f, ...flags);
    stopped(result, /^animatic: Files in the way\./m);
    for (const name of outputs) {
      assert.ok(result.output.includes("  " + f.file(name) + "\n"), name);
      assert.equal(f.read(name), "mine " + name);
    }
    assert.match(result.output, /Move them, or put this animatic elsewhere with --to <folder>/);
    assert.deepEqual(fs.readdirSync(f.file("."), { recursive: true }).sort(), before);
  }
});

for (const [label, make] of [
  ["folder", file => fs.mkdirSync(file)],
  ["link to a folder", file => fs.symlinkSync(path.dirname(file), file, "junction")],
  ["link to nothing", file => fs.symlinkSync(file + ".gone", file, "junction")],
]) {
  test("trap: DYD-4018, a folder or a link at one output's path hid the other files in the way. | a " + label + " at an output's path is listed with the other files in the way", t => {
    const f = project(t);
    make(f.file("animatic.mp4"));
    f.put("sheet.png", "mine");
    const result = build(f);
    stopped(result, /in the way/);
    assert.deepEqual(result.output.match(/^ {2}.*$/gm).sort(), ["  " + f.file("animatic.mp4"), "  " + f.file("sheet.png")]);
    assert.ok(!fs.lstatSync(f.file("animatic.mp4")).isFile());
  });
}

test("trap: DYD-3992, a storyboard of the same file name replaced another one's animatic in a shared --to folder. | another folder's storyboard of the same name does not replace files, and the first still does", t => {
  const f = project(t);
  for (const name of ["one", "two"]) f.put(name + "/story.json", JSON.stringify([{ image: "../art.png", say: "Hello from " + name }]));
  succeeds(buildOf(f, "one/story.json", "--to", "shared"), /no warnings/);
  const files = () => outputs.map(name => f.read("shared/" + name));
  const before = files();
  const result = buildOf(f, "two/story.json", "--to", "shared");
  stopped(result, /in the way/);
  assert.equal(result.output.match(/^ {2}.*$/gm).length, outputs.length);
  assert.deepEqual(files(), before);
  fs.symlinkSync(f.file("one"), f.file("alias"), "junction");
  succeeds(buildOf(f, "alias/story.json", "--to", "shared"), /no warnings/);
});

test("contract: animatic/SKILL.md, one new folder is the way out for every output, on this build and the next. | --to builds beside files that are in the way, and rebuilds there", t => {
  const f = project(t);
  for (const name of outputs) f.put(name, "mine " + name);
  succeeds(build(f, "--to", "next"), /no warnings/);
  succeeds(build(f, "--to", "next"), /voiced 0 lines \(1 cached\)\nrendered 0 frames \(1 unchanged\)|rendered 0 frames \(1 unchanged\)\nvoiced 0 lines \(1 cached\)/);
  for (const name of outputs) {
    assert.equal(f.read(name), "mine " + name);
    assert.ok(fs.existsSync(f.file("next/" + name)), name);
  }
});

test("contract: animatic/SKILL.md, a build replaces what an earlier one made, unless it changed since. | a rebuild replaces its own files until one of them is edited", t => {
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

for (const [label, change] of [
  ["missing", (f, name) => fs.rmSync(f.file(name))],
  ["damaged", (f, name) => f.put(name, f.read(name).slice(0, -20))],
  ["empty", (f, name) => f.put(name, "null")],
  ["another storyboard's", (f, name) => f.put(name, f.read(name).replace("story.json", "other.json"))],
]) {
  test("contract: DYD-3992 point 3, only a readable record of this storyboard counts. | a record that is " + label + " counts as none", t => {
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

for (const [label, name] of [["arrives at", "animatic.mp4"], ["changes at", "sheet.png"]]) {
  test("contract: DYD-3992 point 1, the outputs are checked once more right before publishing. | a file that " + label + " an output's path during the build is kept", t => {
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

test("contract: DYD-3992 point 3, two builds at once leave records a later build can use. | two builds of one storyboard at once leave usable records", t => {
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

test("contract: DYD-3992 point 3, records that disagree after two builds at once still let a later build replace its own frame. | a rebuild carries on the record that matches the file", t => {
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

test("trap: DYD-3977, an output on a drive that does not exist failed with a full call stack. | an output on a missing drive names the drive", t => {
  const f = project(t, `
    const look = fs.lstatSync;
    const root = path.parse(process.cwd()).root;
    fs.lstatSync = (file, options) => String(file) === root || String(file).startsWith(root + "unplugged") ? undefined : look(file, options);`);
  const root = path.parse(f.file(".")).root;
  stopped(build(f, "-o", root + "unplugged" + path.sep + "movie.mp4"), /^animatic: Unavailable drive or folder: /m);
});
