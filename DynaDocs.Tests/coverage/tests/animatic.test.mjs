import assert from "node:assert/strict";
import { spawnSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { test } from "node:test";
import { fileURLToPath } from "node:url";

const script = fileURLToPath(new URL("../../../skills/productivity/animatic/scripts/animatic.mjs", import.meta.url));
const model = "models/onnx-community/Kokoro-82M-v1.0-ONNX";
const weights = model + "/onnx/model_quantized.onnx";

function fixture(t) {
  const root = fs.mkdtempSync(path.join(os.tmpdir(), "animatic test "));
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  const file = (name) => path.join(root, name);
  function put(name, data) {
    fs.mkdirSync(path.dirname(file(name)), { recursive: true });
    fs.writeFileSync(file(name), data);
  }
  put("story.json", '[{"say":"Hello","frame":{"type":"title","headline":"Test"}}]');
  put("rates.json", '{"kokoro:af_heart":2.7,"kokoro:af_bella":2.5}');
  put("node_modules/playwright/index.js", 'exports.chromium = { executablePath: () => process.env.TEST_BROWSER || process.execPath };');
  put("node_modules/shiki/index.js", "exports.createHighlighter = () => {};");
  put("node_modules/shiki/dist/index.mjs", "export function createHighlighter() {}");
  put("node_modules/kokoro-js/package.json", '{"main":"dist/kokoro.cjs"}');
  put("node_modules/kokoro-js/voices/af_heart.bin", "heart");
  put("node_modules/kokoro-js/voices/af_bella.bin", "bella");
  put("node_modules/@huggingface/transformers/index.js", "exports.env = { allowRemoteModels: true };");
  for (const name of ["config", "tokenizer", "tokenizer_config"]) put(model + "/" + name + ".json", "{}");
  put(weights, "weights");
  put("node_modules/kokoro-js/dist/kokoro.cjs", `
    const fs = require("node:fs");
    const { env } = require("@huggingface/transformers");
    exports.KokoroTTS = { async from_pretrained() {
      const file = "${weights}";
      if (process.env.LOSE_WEIGHTS && fs.existsSync(file)) fs.renameSync(file, "lost");
      if (!fs.existsSync(file)) {
        if (!env.allowRemoteModels) throw Error("missing offline model");
        fs.appendFileSync("actions", "download ");
        fs.writeFileSync(file, "restored");
      }
      return { voices: {af_heart:{}, af_bella:{}}, generate() { process.exit(88); } };
    }};
  `);
  put("tools.mjs", `
    import child from "node:child_process";
    import fs from "node:fs";
    import { syncBuiltinESMExports } from "node:module";
    child.spawnSync = (command) => {
      if (["ffmpeg", "ffprobe"].includes(command)) return {status:0};
      if (["sh", "where"].includes(command)) return {status:0};
      fs.appendFileSync("actions", command + " ");
      if (command === "npm" && fs.existsSync("node_modules/shiki.absent")) {
        fs.renameSync("node_modules/shiki.absent", "node_modules/shiki");
        return {status:0};
      }
      return {status:1};
    };
    syncBuiltinESMExports();
  `);
  function run(verb, extra = [], env = {}) {
    const input = { say: ["Hello"], speak: ["story.json"], build: ["story.json"], render: ["story.json"] };
    const result = spawnSync(process.execPath, ["--import", "./tools.mjs", script, verb, ...(input[verb] ?? []),
      "--engine", "kokoro", "--voice", "af_heart", ...extra], {
      cwd: root, encoding: "utf8", timeout: 15000, env: { ...process.env, ANIMATIC_HOME: root, ...env },
    });
    if (result.error) throw result.error;
    return { status: result.status, output: result.stdout + result.stderr };
  }
  return {
    run, hide: (name) => fs.renameSync(file(name), file(name + ".absent")),
    actions: () => fs.existsSync(file("actions")) ? fs.readFileSync(file("actions"), "utf8") : "",
  };
}

function stopped(result, problem) {
  assert.equal(result.status, 1, result.output);
  assert.match(result.output, problem);
  assert.doesNotMatch(result.output, /Ready\./);
}

// Job: trap: DYD-2463, a cached speech rate outlives the model.
test("only approved setup can recover missing weights despite a saved rate", (t) => {
  const { run, hide, actions } = fixture(t);
  hide(weights);
  for (const verb of ["setup", "check", "say", "speak", "render", "build"]) {
    stopped(run(verb), /Kokoro.*model/i);
    assert.equal(actions(), "", verb);
  }
  stopped(run("setup", ["--approved", "false", "--force"]), /approv/i);
  assert.equal(actions(), "");
  const recovery = run("setup", ["--approved"]);
  assert.equal(recovery.status, 0, recovery.output);
  assert.match(recovery.output, /Ready\./);
  assert.equal(run("check").status, 0);
  assert.equal(actions(), "download ");
  hide(model + "/tokenizer.json");
  stopped(run("build", ["--approved", "--force"]), /tokenizer/);
  assert.equal(actions(), "download ");
});

// Job: trap: DYD-2524, build ran setup when a package disappeared.
test("a missing package stops rendering and building without npm, even with force", (t) => {
  const { run, hide, actions } = fixture(t);
  hide("node_modules/shiki");
  for (const verb of ["build", "render", "say", "speak", "check", "setup"]) {
    const result = run(verb, ["--force"]);
    assert.equal(actions(), "", result.output);
    stopped(result, /shiki/i);
  }
  const restored = run("setup", ["--approved"]);
  assert.equal(restored.status, 0, restored.output);
  assert.equal(actions(), "npm ");
  stopped(run("render", [], { TEST_BROWSER: "missing-chromium" }), /Chromium/);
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
