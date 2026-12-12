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
              on() {}, async setContent(html) { fs.writeFileSync("page.html", html); }, async goto() {}, async close() {},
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
      if (process.env.FAIL_VERIFY && env.cacheDir === process.cwd() + path.sep + "models" && fs.readFileSync(file, "utf8") === "restored") throw Error("failed final verification");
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
    import path from "node:path";
    const rename = fs.renameSync;
    fs.renameSync = (src, dest) => {
      if (process.env.FAIL_PUBLISH && (dest === path.resolve("${weights}") || dest === path.resolve("${model}")) && !fs.existsSync("injected")) {
        fs.writeFileSync("injected", "yes");
        throw Error("publish blocked");
      }
      rename(src, dest);
    };
    child.execFileSync = command => {
      if (command !== "ffprobe") throw Error(command);
      return JSON.stringify({format:{duration:30},streams:[{codec_type:"video",avg_frame_rate:"30/1",nb_frames:900,pix_fmt:"yuv420p"},{codec_type:"audio"}]});
    };
    child.spawn = (command, args) => {
      if (!["ffmpeg", "espeak"].includes(command)) throw Error(command);
      const proc = new EventEmitter();
      proc.stdin = { end() {} };
      setImmediate(() => proc.emit("close", 0));
      if (args.includes("-nostats")) {
        proc.stdout = proc.stderr = new EventEmitter();
        process.nextTick(() => proc.stdout.emit("data", "All:1 ".repeat(15) + "mean_volume: -20"));
        return proc;
      }
      const bytes = process.env.WPS ? 2 * Math.round(48000 * 20 / Number(process.env.WPS)) : 2;
      const wav = Buffer.alloc(44 + bytes, 24);
      wav.write("RIFF"); wav.write("WAVEfmt ", 8); wav.writeUInt32LE(16, 16);
      wav.writeUInt16LE(1, 20); wav.writeUInt16LE(1, 22); wav.writeUInt32LE(48000, 24);
      wav.writeUInt16LE(16, 34); wav.write("data", 36); wav.writeUInt32LE(bytes, 40);
      fs.writeFileSync(command === "ffmpeg" ? args.at(-1) : args[args.indexOf("-w") + 1], wav);
      return proc;
    };
    child.spawnSync = (command, args, options) => {
      if (command === "ffmpeg" && args.includes("libx264")) fs.writeFileSync(args.at(-1), "video");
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
        const global = !args.includes("--global=false") && (options.env.NPM_CONFIG_GLOBAL === "true" || process.env.TEST_GLOBAL);
        const prefix = args.find(arg => arg.startsWith("--prefix="))?.slice(9) || options.env.npm_config_prefix || process.env.TEST_PREFIX || ".";
        fs.writeFileSync("npm-target", path.resolve(options.cwd, prefix, global ? "lib/node_modules" : "node_modules"));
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
    run, put, file, read: name => fs.readFileSync(file(name), "utf8"), hide: (name) => fs.renameSync(file(name), file(name + ".absent")),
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

// Job: trap: DYD-2539, inherited npm settings redirect an approved local install.
test("npm uses the disclosed local destination despite a changed global prefix", t => {
  const { run, hide, file, read } = fixture(t);
  hide("node_modules/shiki");
  const approved = approval(run, /shiki/i);
  succeeds(run("setup", approved, {
    NPM_CONFIG_GLOBAL: "true", npm_config_prefix: file("elsewhere"),
    TEST_GLOBAL: "true", TEST_PREFIX: file("configured-prefix"),
  }), /check/);
  assert.equal(read("npm-target"), file("node_modules"));
});

// Job: trap: DYD-2539, the last blocked file used to leave three new files installed.
for (const failure of ["directory", "FAIL_PUBLISH", "FAIL_VERIFY"]) {
  test("model repair preserves the old bundle on " + failure, t => {
    const { run, put, read, hide, file } = fixture(t);
    const configs = ["config", "tokenizer", "tokenizer_config"].map(name => model + "/" + name + ".json");
    put(model + "/notes", "unrelated");
    for (const name of configs) put(name, "old " + name);
    put(weights, "corrupt");
    if (failure === "directory") {
      hide(weights);
      fs.mkdirSync(file(weights));
    }
    const approved = approval(run, /model/i);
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
