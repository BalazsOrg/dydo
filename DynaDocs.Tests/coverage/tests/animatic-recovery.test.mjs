import assert from "node:assert/strict";
import fs from "node:fs";
import path from "node:path";
import { test } from "node:test";
import { approval, fixture, model, stopped, succeeds, weights } from "./animatic-fixture.mjs";

const browser = { TEST_BROWSER: "chromium-123" };
const lock = "models/.kokoro-repair.lock";
const link = (file, target, alias) => fs.symlinkSync(file(target), file(alias), "junction");

// Job: trap: DYD-2573, an unchanged alias redirected an approved acquisition.
for (const cache of ["models", "browsers"]) {
  test("setup binds the resolved " + cache + " destination including new directories", t => {
    const { file, run, read, hide, actions } = fixture(t);
    const isModel = cache === "models";
    if (isModel) hide(cache);
    const env = isModel ? {} : { ...browser, PLAYWRIGHT_BROWSERS_PATH: file("alias/browsers") };
    for (const dir of ["first", "second"]) fs.mkdirSync(file(dir));
    link(file, "first", "alias");
    if (isModel) {
      fs.mkdirSync(file("first/models"));
      fs.mkdirSync(file("second/models"));
      link(file, "alias/models", "models");
    }
    const problem = isModel ? /Kokoro model/ : /Chromium/;
    const step = approval(run, problem, env);
    assert.ok(!fs.existsSync(file("first/" + cache + (isModel ? "/onnx-community" : ""))));
    hide("alias");
    link(file, "second", "alias");
    const result = run("setup", step, env);
    assert.equal(actions(), "", result.output);
    stopped(result, /approval/);
    const destination = file("second/" + cache);
    assert.ok(result.output.includes(destination), result.output);
    succeeds(run("setup", approval(run, problem, env), env), /check/);
    if (isModel) assert.equal(read("second/" + weights), "restored");
    else assert.equal(read("browser-target"), destination);
    succeeds(run("check", [], env), /Ready/);
  });
}

// Job: trap: DYD-2573, supporting binaries can escape a stable browser root.
test("browser setup rejects an ambiguous supporting binary destination", t => {
  const { run, file, actions } = fixture(t);
  const step = approval(run, /Chromium/, browser);
  fs.mkdirSync(file("browsers"));
  fs.mkdirSync(file("elsewhere"));
  link(file, "elsewhere", "browsers/ffmpeg-456");
  stopped(run("setup", step, browser), /destination/i);
  assert.equal(actions(), "");
});

// Job: trap: DYD-2573, the same browser executable can have a different supporting revision.
test("browser approval expires on a changed supporting binary revision", t => {
  const { run, put, actions } = fixture(t);
  const step = approval(run, /Chromium/, browser);
  put("node_modules/playwright-core/browsers.json", '{"browsers":[{"name":"chromium","revision":"123"},{"name":"ffmpeg","revision":"789"}]}');
  stopped(run("setup", step, browser), /approval/);
  assert.equal(actions(), "");
});

// Job: trap: DYD-2573, libx264 alone cannot create a playable narrated MP4.
for (const missing of ["aac", "mp4", "audio stream"]) {
  test("full readiness rejects missing " + missing + " without blocking standalone stages", t => {
    const { run, actions } = fixture(t);
    const env = missing === "audio stream" ? { EMPTY_AUDIO: "1" } : { MISSING_CODEC: missing };
    succeeds(run("check"), /Ready/);
    for (const verb of ["check", "build"]) stopped(run(verb, [], env), /AAC.*MP4/i);
    succeeds(run("say", ["--engine", "espeak"], env), /sample.wav/);
    succeeds(run("render", [], env), /rendered/);
    assert.equal(actions(), "");
  });
}

function interrupt(t, point) {
  const f = fixture(t);
  f.put(weights, "corrupt");
  f.put(model + "/notes", "unrelated");
  const approved = approval(f.run, /invalid ONNX/);
  const result = f.run("setup", approved, { INTERRUPT: point });
  assert.equal(result.status, 72, result.output);
  return { ...f, approved };
}

// Job: trap: DYD-2573, interruption strands a lock and sometimes the old bundle.
for (const point of ["before", "moved", "published"]) {
  test("model recovery is local and separately approved after interruption at " + point, t => {
    const { run, file, read, approved, actions } = interrupt(t, point);
    const recover = approval(run, /recover/i);
    assert.notDeepEqual(recover, approved);
    stopped(run("setup", approved), /recover/i);
    assert.equal(fs.existsSync(file(model)), point !== "moved");
    assert.ok(fs.existsSync(file(lock)));
    succeeds(run("setup", recover), /check/);
    assert.equal(read(model + "/notes"), "unrelated");
    assert.ok(!fs.existsSync(file(lock)));
    assert.equal(actions(), "download ");
    if (point !== "published") {
      assert.equal(read(weights), "corrupt");
      stopped(run("setup", approved), /approval/);
      assert.equal(actions(), "download ");
      succeeds(run("setup", approval(run, /invalid ONNX/)), /check/);
    }
    succeeds(run("check"), /Ready/);
    assert.equal(read(weights), "restored");
  });
}

// Job: trap: DYD-2573, a failed writer may have been superseded.
test("model recovery keeps a newer bundle and retains the previous one", t => {
  const { run, file, read, put, actions } = interrupt(t, "moved");
  const recovery = approval(run, /recover/i);
  put(weights, "newer");
  put(model + "/notes", "later");
  stopped(run("setup", recovery), /approval/);
  const result = run("setup", approval(run, /recover/i));
  succeeds(result, /check/);
  assert.equal(read(weights), "newer");
  assert.equal(read(model + "/notes"), "later");
  const saved = fs.readdirSync(file("models")).find(name => name.startsWith(".kokoro-recovered-"));
  assert.ok(saved, result.output);
  assert.ok(result.output.includes(path.join(file("models"), saved)), result.output);
  assert.equal(read("models/" + saved + "/previous/notes"), "unrelated");
  assert.equal(actions(), "download ");
});

// Job: trap: DYD-2573, missing or unverifiable owner data must not be treated as stale.
test("model recovery leaves an uncertain owner and its contents alone", t => {
  const { run, put, read, actions } = fixture(t);
  put(weights, "corrupt");
  const step = approval(run, /invalid ONNX/);
  put(lock + "/unknown", "keep");
  for (const verb of ["check", "setup"]) {
    const result = run(verb, step);
    stopped(result, /ownership.*inspect/i);
    assert.doesNotMatch(result.output, /setup --approved/);
  }
  assert.equal(read(lock + "/unknown"), "keep");
  assert.equal(actions(), "");
});

// Job: trap: DYD-2573, the pipeline gate hid an unrelated standalone recovery step.
for (const stage of ["speech", "render"]) {
  test("standalone " + stage + " recovery works without the video encoder", t => {
    const { run, hide, actions } = fixture(t);
    const speech = stage === "speech";
    const flags = ["--stage", stage];
    const env = { NO_X264: "1" };
    if (speech) {
      hide(weights);
      hide("node_modules/playwright");
    } else {
      env.TEST_BROWSER = browser.TEST_BROWSER;
      hide("node_modules/kokoro-js");
    }
    stopped(run(speech ? "say" : "render", [], env), new RegExp("check --stage " + stage));
    const selected = (verb, extra, environment) => run(verb, [...flags, ...extra], environment);
    const step = approval(selected, speech ? /Kokoro/ : /Chromium/, env);
    succeeds(selected("setup", step, env), /check/);
    succeeds(selected("check", [], env), new RegExp("Ready for " + stage));
    stopped(run("check", [], env), /libx264/);
    assert.equal(actions(), speech ? "download " : "browser ");
  });
}

// Job: trap: DYD-2573, a local npm prefix can contain a redirected install tree.
test("npm stops before writing through a redirected node_modules", t => {
  const { file, hide, run, actions } = fixture(t);
  hide("node_modules");
  const approved = approval(run, /playwright/);
  fs.mkdirSync(file("external"));
  link(file, "external", "node_modules");
  stopped(run("setup", approved), /destination/);
  assert.equal(actions(), "");
  assert.ok(!fs.existsSync(file("package.json")));
});
