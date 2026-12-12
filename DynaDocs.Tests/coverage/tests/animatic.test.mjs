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
  put("node_modules/playwright/index.js", `
    const fs = require("node:fs");
    exports.chromium = {
      executablePath: () => fs.existsSync("browser-installed") ? process.execPath : process.env.TEST_BROWSER || process.execPath,
      async launch({executablePath}) {
        if (executablePath !== this.executablePath()) throw Error("wrong browser");
        if (process.env.BROKEN_BROWSER) throw Error("shared library missing");
        return {
          async newPage() {
            return {
              on() {}, async setContent() {}, async close() {},
              async evaluate() { return { fixes: [], warns: [], cut: [], lit: 0 }; },
              async screenshot({path}) { fs.writeFileSync(path, "frame"); },
            };
          },
          async close() {},
        };
      },
    };
  `);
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
    const path = require("node:path");
    const { env } = require("@huggingface/transformers");
    exports.KokoroTTS = { async from_pretrained(id) {
      const dir = path.join(env.cacheDir, id);
      const file = path.join(dir, "onnx/model_quantized.onnx");
      if (process.env.LOSE_WEIGHTS && fs.existsSync(file)) fs.renameSync(file, "lost");
      if (!fs.existsSync(file)) {
        if (!env.allowRemoteModels) throw Error("missing offline model");
        fs.appendFileSync("actions", "download ");
        fs.mkdirSync(path.dirname(file), {recursive:true});
        for (const name of ["config", "tokenizer", "tokenizer_config"]) fs.writeFileSync(path.join(dir, name + ".json"), "{}");
        fs.writeFileSync(file, process.env.BAD_DOWNLOAD ? "corrupt" : "restored");
      }
      if (fs.readFileSync(file, "utf8") === "corrupt") {
        throw Error("invalid ONNX");
      }
      return { voices: {af_heart:{}, af_bella:{}}, generate() { process.exit(88); } };
    }};
  `);
  put("tools.mjs", `
    import child from "node:child_process";
    import fs from "node:fs";
    import { syncBuiltinESMExports } from "node:module";
    import { EventEmitter } from "node:events";
    child.spawn = (command, args) => {
      if (!["ffmpeg", "espeak"].includes(command)) throw Error(command);
      const proc = new EventEmitter();
      proc.stdin = { end() {} };
      const wav = Buffer.alloc(46);
      wav.write("RIFF"); wav.write("WAVEfmt ", 8); wav.writeUInt32LE(16, 16);
      wav.writeUInt16LE(1, 20); wav.writeUInt16LE(1, 22); wav.writeUInt32LE(48000, 24);
      wav.writeUInt16LE(16, 34); wav.write("data", 36); wav.writeUInt32LE(2, 40);
      fs.writeFileSync(command === "ffmpeg" ? args.at(-1) : args[args.indexOf("-w") + 1], wav);
      queueMicrotask(() => proc.emit("close", 0));
      return proc;
    };
    child.spawnSync = (command, args) => {
      if (command === process.env.MISSING_BIN) return {status:1};
      if (["ffmpeg", "ffprobe", "espeak"].includes(command)) return {status:0};
      if (command === process.execPath && args.includes("chromium")) {
        fs.appendFileSync("actions", "browser ");
        fs.writeFileSync("browser-installed", "yes");
        return {status:0};
      }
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
    run, put, read: name => fs.readFileSync(file(name), "utf8"), hide: (name) => fs.renameSync(file(name), file(name + ".absent")),
    actions: () => fs.existsSync(file("actions")) ? fs.readFileSync(file("actions"), "utf8") : "",
  };
}

function stopped(result, problem) {
  assert.equal(result.status, 1, result.output);
  assert.match(result.output, problem);
  assert.doesNotMatch(result.output, /Ready\./);
}

function approval(run, problem, env = {}) {
  const result = run("check", [], env);
  stopped(result, problem);
  const match = result.output.match(/setup --approved ([\w-]+)/);
  assert.ok(match, result.output);
  return ["--approved", match[1]];
}

function succeeds(result, expected) {
  assert.equal(result.status, 0, result.output);
  assert.match(result.output, expected);
}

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
test("missing Shiki stops code rendering and building without npm, even with force", (t) => {
  const { run, hide, put, actions } = fixture(t);
  put("story.json", '[{"say":"Hello","frame":{"type":"code","path":"example.js"}}]');
  hide("node_modules/shiki");
  for (const verb of ["build", "render", "check", "setup"]) {
    const result = run(verb, ["--force"]);
    assert.equal(actions(), "", result.output);
    stopped(result, /shiki/i);
  }
  succeeds(run("setup", approval(run, /shiki/i)), /check/);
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

// Job: trap: DYD-2532, a package approval also downloaded undisclosed weights and Chromium.
test("one approval covers only the reported step, even when dependencies change", t => {
  const { run, hide, actions } = fixture(t);
  hide("node_modules/shiki");
  hide(weights);
  stopped(run("setup", ["--approved"]), /approv/i);
  assert.equal(actions(), "");
  const packages = approval(run, /shiki/i);
  const browser = { TEST_BROWSER: "missing-chromium" };
  succeeds(run("setup", packages, browser), /check/);
  assert.equal(actions(), "npm ");
  const installBrowser = approval(run, /Chromium/, browser);
  stopped(run("setup", packages, browser), /Chromium/);
  stopped(run("setup", installBrowser, {TEST_BROWSER:"another-revision"}), /Chromium/);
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
