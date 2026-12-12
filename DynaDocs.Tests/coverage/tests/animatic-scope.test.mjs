import assert from "node:assert/strict";
import fs from "node:fs";
import { test } from "node:test";
import { approval, fixture, stopped, succeeds } from "./animatic-fixture.mjs";

const first = ".animatic-packages-1";

// Job: trap: DYD-2600, ignoring install scripts still lets npm fetch unrelated dependencies.
for (const section of ["dependencies", "devDependencies", "optionalDependencies", "peerDependencies", "overrides", "workspaces"]) {
  test("scoped npm repair ignores root " + section, t => {
    const { run, hide, put, read, file, actions } = fixture(t);
    const manifest = JSON.stringify({ [section]: section === "workspaces" ? ["extra"] : { puppeteer: "24.0.0" } });
    put("package.json", manifest);
    put("package-lock.json", '{"packages":{"node_modules/puppeteer":{"version":"24.0.0"}}}');
    put("node_modules/extra/notes", "keep");
    hide("node_modules/shiki");
    const step = approval(run, /shiki/);
    assert.ok(!fs.existsSync(file(first)));
    assert.equal(actions(), "");
    succeeds(run("setup", step), /check/);
    assert.equal(actions(), "npm ");
    assert.equal(read("package.json"), manifest);
    assert.equal(read("node_modules/extra/notes"), "keep");
    assert.ok(!fs.existsSync(file("node_modules/shiki")));
    assert.equal(read("npm-target"), file(first + "/node_modules"));
    assert.deepEqual(JSON.parse(read("npm-args")).filter(arg => !arg.startsWith("-")), ["install", "shiki"]);
    succeeds(run("check"), /Ready/);
    assert.equal(actions(), "npm ");
  });
}

// Job: contract: DYD-2524, a partial install preserves the other stage and uses the disclosed destination.
test("scoped npm repair preserves existing speech and only supplies missing render tools", t => {
  const { run, hide, file, read, put, actions } = fixture(t);
  put("package.json", '{"dependencies":{"kokoro-js":"^1.0.0"}}');
  hide("node_modules/playwright");
  const render = (verb, flags) => run(verb, ["--stage", "render", ...flags]);
  const step = approval(render, /playwright/);
  assert.ok(render("check", []).output.includes(file(first)));
  succeeds(render("setup", step), /check/);
  assert.deepEqual(JSON.parse(read("npm-args")).filter(arg => !arg.startsWith("-")), ["install", "playwright"]);
  succeeds(run("check"), /Ready/);
  succeeds(run("render"), /rendered/);
  assert.equal(actions(), "npm ");
});

// Job: edge: a failed setup or new occupant must never turn a private destination into an existing npm project.
test("scoped npm repair skips occupied and incomplete destinations", t => {
  const { run, hide, put, read, actions, file } = fixture(t);
  hide("node_modules/shiki");
  const approved = approval(run, /shiki/);
  put(first + "/package.json", "occupied");
  stopped(run("setup", approved), /approval/);
  assert.equal(actions(), "");
  stopped(run("setup", approval(run, /shiki/), { NPM_FAIL: "1" }), /npm failed/);
  const retry = approval(run, /shiki/);
  assert.equal(read(first + "/package.json"), "occupied");
  succeeds(run("setup", retry), /check/);
  assert.equal(read("npm-target"), file(".animatic-packages-3/node_modules"));
  succeeds(run("check"), /Ready/);
});

// Job: trap: DYD-2600, AAC output and WAV input do not establish the ability to convert a fresh line.
for (const missing of ["encoder", "muxer", "resample", "bad rate", "short"]) {
  test("PCM readiness checks " + missing + " for speech and full recording support", t => {
    const { run, actions } = fixture(t);
    const env = { NO_PCM: missing };
    for (const verb of ["check", "build", "say", "speak"]) stopped(run(verb, [], env), /ffmpeg.*WAV/i);
    for (const flags of [[], ["--engine", "espeak"], ["--tts-command", "synthesize {out}"]]) {
      stopped(run("check", ["--stage", "speech", ...flags], env), /ffmpeg.*WAV/i);
    }
    succeeds(run("check", ["--stage", "render"], env), /Ready/);
    stopped(run("check", ["--engine", "sapi"], env), /ffmpeg.*WAV/i);
    succeeds(run("check", ["--stage", "speech", "--engine", "sapi"], { ...env, MISSING_BIN: "ffmpeg" }), /Ready/);
    assert.equal(actions(), "");
  });
}

// Job: trap: DYD-2600, sheet scratch was a caller's existing file even when page creation failed.
for (const point of ["success", "create", "navigate", "capture"]) {
  test("scratch sheet preserves neighboring files on " + point, t => {
    const { run, file, read, put, actions } = fixture(t);
    put("output/.sheet.html", "existing");
    put("build/999.png", "unrelated");
    const scratch = file("output");
    const result = run("render", ["--sheet", "output/view.png"], {
      SHEET_FAIL: point, TMPDIR: scratch, TMP: scratch, TEMP: scratch,
    });
    if (point === "success") {
      succeeds(result, /rendered/);
      assert.equal(read("output/view.png"), "frame");
    } else stopped(result, new RegExp("sheet failed " + point));
    assert.equal(read("output/.sheet.html"), "existing");
    assert.equal(read("build/999.png"), "unrelated");
    assert.deepEqual(fs.readdirSync(scratch).sort(), point === "success" ? [".sheet.html", "view.png"] : [".sheet.html"]);
    assert.equal(actions(), "");
  });
}

// Job: trap: DYD-2600, neighboring source files are never scratch, including prefix matches.
for (const engine of ["kokoro", "espeak", "command", "sapi"]) {
  test("scratch speech preserves existing sources for " + engine, t => {
    const { run, file, read, put } = fixture(t);
    const names = ["sample.src.wav", "sample.src.txt", "sample.src.notes"];
    for (const name of names) put(name, "existing");
    const flags = engine === "command" ? ["--tts-command", "synthesize {out}"] : ["--engine", engine, "--voice", engine === "kokoro" ? "af_heart" : "test"];
    succeeds(run("say", flags, { SYNTH_OK: "1", SENTINELS: "1" }), /sample.wav/);
    for (const name of [...names, ...fs.readdirSync(file(".")).filter(n => n.startsWith(".sapi-"))]) assert.equal(read(name), "existing");
    assert.equal(fs.readdirSync(file(".")).filter(n => n.startsWith(".sapi-")).length, 1);
    assert.match(read("sample.wav"), /^RIFF/);
  });
}

// Job: trap: DYD-2600, verifying the MP4 must leave neighboring concat lists untouched.
test("scratch verification leaves the caller's concat list alone", t => {
  const { run, file, read } = fixture(t);
  succeeds(run("build", ["--engine", "espeak", "--target", "0"], { SENTINELS: "1", WPS: "20", EXPECT_FRAMES: "39" }), /no warnings/);
  const refs = fs.readdirSync(file(".")).filter(name => name.startsWith(".verify-"));
  assert.equal(refs.length, 1);
  assert.equal(read(refs[0]), "existing");
});

// Job: contract: a clean install provides the supported dependencies without importing another graph.
test("scoped npm repair can supply a clean package tree", t => {
  const { run, hide, file, read, actions } = fixture(t);
  hide("node_modules");
  const approved = approval(run, /playwright.*shiki.*kokoro-js/);
  assert.equal(actions(), "");
  succeeds(run("setup", approved), /check/);
  assert.equal(read("npm-target"), file(first + "/node_modules"));
  assert.ok(!fs.existsSync(file("package.json")));
  succeeds(run("check"), /Ready/);
  succeeds(run("build", ["--target", "0"], { SYNTH_OK: "1", WPS: "20", EXPECT_FRAMES: "39" }), /no warnings/);
  assert.equal(actions(), "npm ");
});
