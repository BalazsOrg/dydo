import assert from "node:assert/strict";
import { once } from "node:events";
import fs from "node:fs";
import { test } from "node:test";
import { approval, fixture, model, stopped, succeeds, weights } from "./animatic-fixture.mjs";

// Job: trap: DYD-2463, a cached speech rate outlives the model.
test("only approved setup can recover missing weights despite a saved rate", (t) => {
  const { run, hide, actions } = fixture(t);
  hide(weights);
  for (const verb of ["setup", "check", "say", "speak", "build"]) {
    stopped(run(verb), /Kokoro.*model/i);
    assert.equal(actions(), "", verb);
  }
  stopped(run("setup", ["--approved", "false", "--force"]), /approv/i);
  assert.equal(actions(), "");
  const allowed = approval(run, /Kokoro.*model/i);
  succeeds(run("setup", allowed), /check/);
  assert.equal(run("check").status, 0);
  assert.equal(actions(), "download ");
  hide(model + "/tokenizer.json");
  stopped(run("build", ["--approved", "--force"]), /tokenizer/);
  assert.equal(actions(), "download ");
});

// Job: trap: DYD-2524, build ran setup when a package disappeared.
test("missing Shiki stops a full build without npm, even with force", (t) => {
  const { run, hide, put, actions } = fixture(t);
  put("story.json", '[{"say":"Hello","frame":{"type":"code","path":"example.js"}}]');
  hide("node_modules/shiki");
  for (const verb of ["build", "check", "setup"]) {
    const result = run(verb, ["--force"]);
    assert.equal(actions(), "", result.output);
    stopped(result, /shiki/i);
  }
  succeeds(run("setup", approval(run, /shiki/i)), /check/);
  assert.equal(actions(), "npm ");
  stopped(run("render", [], { TEST_BROWSER: "chromium-123" }), /Chromium/);
  assert.equal(actions(), "npm ");
});

// Job: trap: DYD-2524, session consent and voice rates hid the actual selected voice.
test("fresh checks reuse either installed voice and detect loss of its local data", (t) => {
  const { run, hide, actions } = fixture(t);
  const bella = ["--voice", "af_bella"];
  for (const flags of [[], bella]) {
    const result = run("check", flags);
    assert.equal(result.status, 0, result.output);
    assert.match(result.output, /Ready\./);
  }
  hide("node_modules/kokoro-js/voices/af_bella.bin");
  stopped(run("check", bella), /af_bella/);
  stopped(run("say", bella), /af_bella/);
  assert.equal(run("check").status, 0);
  assert.equal(actions(), "");
});

// Job: trap: DYD-2524, a recipe can trigger an implicit tool or voice download.
test("custom voice checks reject on-demand installers and absent Piper models", (t) => {
  const { run, actions } = fixture(t);
  stopped(run("check", ["--tts-command", "npx some-voice {text} {out}"]), /installer/);
  stopped(run("check", ["--tts-command", "piper --model missing.onnx --output_file {out}.wav"]), /missing.onnx/);
  assert.equal(actions(), "");
});

// Job: edge: lose weights inside the model loader after all local checks.
test("speech and build cannot download even when the cache vanishes during loading", (t) => {
  for (const verb of ["say", "speak", "build"]) {
    const { run, actions } = fixture(t);
    const result = run(verb, [], { LOSE_WEIGHTS: "1" });
    assert.equal(actions(), "", verb);
    stopped(result, /model/i);
  }
});

// Job: trap: DYD-2532, a package approval also downloaded undisclosed weights and Chromium.
test("one approval covers only the reported step, even when dependencies change", t => {
  const { run, hide, actions } = fixture(t);
  hide("node_modules/shiki");
  hide(weights);
  stopped(run("setup", ["--approved"]), /approv/i);
  assert.equal(actions(), "");
  const packages = approval(run, /shiki/i);
  const browser = { TEST_BROWSER: "chromium-123" };
  succeeds(run("setup", packages, browser), /check/);
  assert.equal(actions(), "npm ");
  const installBrowser = approval(run, /Chromium/, browser);
  stopped(run("setup", packages, browser), /Chromium/);
  stopped(run("setup", installBrowser, {TEST_BROWSER:"chromium-124"}), /Chromium/);
  stopped(run("setup", installBrowser), /model/);
  assert.equal(actions(), "npm ");
  succeeds(run("setup", installBrowser, browser), /check/);
  stopped(run("check", [], browser), /model/);
  assert.equal(actions(), "npm browser ");
});

// Job: trap: DYD-2532, npm can reconcile a changed manifest after the user approved its old contents.
test("package approval expires when the install manifest changes", t => {
  const { run, hide, put, actions } = fixture(t);
  hide("node_modules/shiki");
  const approved = approval(run, /shiki/i);
  put("package.json", '{"dependencies":{"another-package":"1.0.0"}}');
  stopped(run("setup", approved), /approval/);
  assert.equal(actions(), "");
});

// Job: trap: DYD-2532, executable Chromium exits at launch.
test("check reports Chromium startup failure even when its executable exists", t => {
  const { run, actions } = fixture(t);
  stopped(run("check", [], { BROKEN_BROWSER: "1" }), /Chromium.*shared library missing/);
  assert.equal(actions(), "");
});

// Job: trap: DYD-2532, unrelated renderer dependencies stopped native speech.
test("say and speak work with only native speech and ffmpeg", t => {
  const { run, hide, read, actions } = fixture(t);
  hide("node_modules");
  const flags = ["--engine", "espeak", "--voice", "en", "--css", "absent.css"];
  const env = { MISSING_BIN: "ffprobe" };
  succeeds(run("say", flags, env), /sample.wav/);
  assert.match(read("sample.wav"), /^RIFF/);
  succeeds(run("speak", flags, env), /voiced 1 line/);
  assert.equal(actions(), "");
});

// Job: trap: DYD-2532, rendering a title required a voice and the stitcher.
test("render works without speech, code highlighting or ffmpeg", t => {
  const { run, hide, read, actions } = fixture(t);
  hide("node_modules/kokoro-js");
  hide("node_modules/shiki");
  hide(weights);
  succeeds(run("render", [], { MISSING_BIN: "ffmpeg" }), /rendered 1 frame/);
  assert.equal(read("build/01.png"), "frame");
  assert.equal(actions(), "");
});

// Job: trap: DYD-2532, an invalid nonempty model survived every setup.
test("model approval stages and verifies a replacement before repairing rejected weights", t => {
  const { run, put, read, actions } = fixture(t);
  put(weights, "corrupt");
  stopped(run("build"), /invalid ONNX/);
  stopped(run("setup", ["--approved"]), /invalid ONNX/);
  assert.equal(actions(), "");
  const modelStep = approval(run, /invalid ONNX/);
  stopped(run("setup", modelStep, { BAD_DOWNLOAD: "1" }), /invalid ONNX/);
  assert.equal(read(weights), "corrupt");
  succeeds(run("setup", modelStep), /check/);
  assert.equal(read(weights), "restored");
  succeeds(run("check"), /Ready\./);
  assert.equal(actions(), "download download ");
});

// Job: trap: DYD-2539, inherited npm settings redirect an approved local install.
test("npm uses the disclosed local destination despite a changed global prefix", t => {
  const { run, hide, file, read } = fixture(t);
  hide("node_modules/shiki");
  const approved = approval(run, /shiki/i);
  succeeds(run("setup", approved, {
    NPM_CONFIG_GLOBAL: "true", npm_config_prefix: file("elsewhere"),
    TEST_GLOBAL: "true", TEST_PREFIX: file("configured-prefix"),
  }), /check/);
  assert.equal(read("npm-target"), file(".animatic-packages-1/node_modules"));
});

// Job: trap: DYD-2539, the last blocked file used to leave three new files installed.
for (const failure of ["directory", "FAIL_PUBLISH", "FAIL_VERIFY"]) {
  test("model repair preserves the old bundle on " + failure, t => {
    const { run, put, read, hide, file } = fixture(t);
    const configs = ["config", "tokenizer", "tokenizer_config"].map(name => model + "/" + name + ".json");
    put(model + "/notes", "unrelated");
    for (const name of configs) put(name, "old " + name);
    put(weights, "corrupt");
    if (failure === "directory") hide(weights);
    const approved = approval(run, /model/i);
    if (failure === "directory") {
      fs.mkdirSync(file(weights));
      const blocked = run("check");
      stopped(blocked, /expected a model file/);
      assert.doesNotMatch(blocked.output, /--approved/);
    }
    const result = run("setup", approved, { [failure]: "1" });
    stopped(result, /repair failed/);
    const reason = { directory: /expected a model file/, FAIL_PUBLISH: /publish blocked/, FAIL_VERIFY: /failed final verification/ };
    assert.match(result.output, reason[failure]);
    for (const name of configs) assert.equal(read(name), "old " + name);
    if (failure === "directory") {
      assert.ok(fs.statSync(file(weights)).isDirectory());
      fs.renameSync(file(weights), file("obstruction"));
    } else {
      assert.equal(read(weights), "corrupt");
    }
    succeeds(run("setup", approval(run, /model/i)), /check/);
    succeeds(run("check"), /Ready/);
    assert.equal(read(weights), "restored");
    assert.equal(read(model + "/notes"), "unrelated");
  });
}

// Job: trap: DYD-2539, the fallback rate rejected a fitting 100-word plan.
for (const speed of [3.5, 2.5]) {
  test("uncalibrated speech respects the target at " + speed + " words per second", t => {
    const { put, run, read, actions, file } = fixture(t);
    const flags = ["--engine", "espeak", "--voice", "en", "--target", "30"];
    put("story.json", JSON.stringify([1, 2, 3, 4, 5].map(i => ({
      say: "word ".repeat(19) + i, frame: { type: "title", headline: "Moment " + i },
    }))));
    const rates = read("rates.json");
    succeeds(run("check", flags), /Ready/);
    assert.equal(read("rates.json"), rates);
    const result = run("build", flags, { WPS: String(speed) });
    if (speed === 3.5) {
      succeeds(result, /no warnings/);
      assert.match(result.output, /voiced 5 lines/);
      assert.equal((result.output.match(/voiced /g) ?? []).length, 1);
      assert.ok(JSON.parse(read("rates.json"))["espeak:en"] > 3);
      assert.equal(read("animatic.mp4"), "video");
    } else {
      assert.equal(result.status, 2, result.output);
      assert.match(result.output, /over the 30s target by about 12s/);
      assert.ok(!fs.existsSync(file("build/01.png")));
      assert.ok(!fs.existsSync(file("animatic.mp4")));
    }
    assert.equal(actions(), "");
  });
}

// Job: trap: DYD-2539, standalone render lost the escaped plain-code fallback.
test("render escapes plain code when Shiki is absent", t => {
  const { hide, put, run, read, actions } = fixture(t);
  hide("node_modules/shiki");
  put("sample.js", "<tag> & value");
  put("story.json", '[{"seconds":2,"frame":{"type":"code","path":"sample.js","src":"sample.js"}}]');
  succeeds(run("render"), /rendered 1 frame/);
  assert.match(read("page.html"), /&lt;tag&gt; &amp; value/);
  assert.doesNotMatch(read("page.html"), /<tag>/);
  assert.equal(read("build/01.png"), "frame");
  assert.equal(actions(), "");
});

// Job: trap: DYD-2566, canonical package paths were compared with an alias.
test("a symlinked home reuses the installed packages and voice", t => {
  const { file, run, read, hide, actions } = fixture(t);
  const target = fs.realpathSync.native(file("."));
  fs.symlinkSync(target, file("alias"), "junction");
  const env = { ANIMATIC_HOME: file("alias") };
  const result = run("check", [], env);
  succeeds(result, /Ready/);
  assert.ok(result.output.includes(target), result.output);
  assert.equal(actions(), "");
  hide("node_modules/shiki");
  succeeds(run("setup", approval(run, /shiki/, env), env), /check/);
  assert.equal(read("npm-target"), file(".animatic-packages-1/node_modules"));
});

// Job: trap: DYD-2566, the same lexical path and manifest authorized a different npm destination.
test("package approval cannot follow a retargeted home with identical manifests", t => {
  const { file, run, put, hide, actions } = fixture(t);
  for (const dir of ["first", "second"]) put(dir + "/package.json", '{"private":true}');
  const env = { ANIMATIC_HOME: file("alias") };
  fs.symlinkSync(file("first"), env.ANIMATIC_HOME, "junction");
  const approved = approval(run, /playwright/, env);
  hide("alias");
  fs.symlinkSync(file("second"), env.ANIMATIC_HOME, "junction");
  const result = run("setup", approved, env);
  assert.equal(actions(), "", result.output);
  stopped(result, /approval/);
  assert.ok(result.output.includes(fs.realpathSync.native(file("second"))), result.output);
});

// Job: edge: a fresh cache may have an existing symlinked ancestor.
test("package check discloses an absent home without creating it", t => {
  const { file, run, actions } = fixture(t);
  fs.symlinkSync(file("."), file("alias"), "junction");
  const result = run("check", [], { ANIMATIC_HOME: file("alias/absent/cache") });
  stopped(result, /playwright/);
  assert.ok(result.output.includes(file("absent/cache")), result.output);
  assert.ok(!fs.existsSync(file("absent")));
  assert.equal(actions(), "");
});

// Job: trap: DYD-2566, PowerShell on PATH alone was enough to accept default SAPI.
for (const missing of ["NO_SYNTH", "NO_VOICE"]) {
  test("default SAPI voice checks fail without " + missing, t => {
    const { run, actions } = fixture(t);
    const flags = ["--engine", "sapi"];
    succeeds(run("check", flags), /Ready/);
    stopped(run("check", flags, { [missing]: "1" }), /SAPI/i);
    assert.equal(actions(), "");
  });
}

// Job: trap: DYD-2566, ffmpeg reported a version but lacked the video encoder.
test("libx264 is required for the pipeline and optional for standalone speech and rendering", t => {
  const { run, actions } = fixture(t);
  const env = { NO_X264: "1" };
  succeeds(run("check"), /Ready/);
  for (const verb of ["check", "build"]) stopped(run(verb, [], env), /libx264/);
  succeeds(run("say", ["--engine", "espeak"], env), /sample.wav/);
  succeeds(run("render", [], env), /rendered/);
  assert.equal(actions(), "");
});

// Job: trap: DYD-2566, an intentionally empty override was rejected as corrupt.
test("render accepts a readable empty stylesheet", t => {
  const { run, put } = fixture(t);
  put("empty.css", "");
  succeeds(run("render", ["--css", "empty.css"]), /rendered/);
});

// Job: trap: DYD-2566, a failed verifier rolled back another process's successful publication.
test("overlapping model repair cannot publish during final verification", async t => {
  const { run, put, read, actions, repairUntilVerification } = fixture(t);
  put(weights, "corrupt");
  put(model + "/config.json", "old");
  put(model + "/notes", "unrelated");
  const approved = approval(run, /invalid ONNX/);
  const first = repairUntilVerification(approved);
  let rival;
  let error = "";
  first.stderr.on("data", chunk => { error += chunk; });
  first.once("message", () => {
    rival = run("setup", approved, { RIVAL: "second" });
    first.send("finish");
  });
  const [status] = await once(first, "close");
  assert.equal(status, 1, error);
  assert.match(error, /failed final verification/);
  stopped(rival, /in progress/);
  assert.equal(actions(), "download ");
  assert.equal(read(weights), "corrupt");
  assert.equal(read(model + "/config.json"), "old");
  assert.equal(read(model + "/notes"), "unrelated");
  succeeds(run("setup", approval(run, /invalid ONNX/)), /check/);
  succeeds(run("check"), /Ready/);
  assert.equal(read(weights), "restored");
  assert.equal(read(model + "/notes"), "unrelated");
});
