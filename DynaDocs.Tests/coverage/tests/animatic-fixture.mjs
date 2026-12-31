import assert from "node:assert/strict";
import { fork, spawnSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { asWritten, bareNames, standIns } from "./animatic-windows.mjs";

const script = fileURLToPath(new URL("../../../skills/productivity/animatic/scripts/animatic.mjs", import.meta.url));
const model = "models/onnx-community/Kokoro-82M-v1.0-ONNX";
const weights = model + "/onnx/model_quantized.onnx";

function fixture(t) {
  const root = fs.realpathSync.native(fs.mkdtempSync(path.join(os.tmpdir(), "animatic test ")));
  t.after(() => fs.rmSync(root, { recursive: true, force: true }));
  const programs = standIns(t);
  const file = (name) => path.join(root, name);
  function put(name, data) {
    fs.mkdirSync(path.dirname(file(name)), { recursive: true });
    fs.writeFileSync(file(name), data);
  }
  put("story.json", '[{"say":"Hello","frame":{"type":"title","headline":"Test"}}]');
  put("rates.json", '{"kokoro:af_heart":2.7,"kokoro:af_bella":2.5}');
  put("node_modules/playwright/index.js", `
    const fs = require("node:fs");
    const path = require("node:path");
    const root = process.env.PLAYWRIGHT_BROWSERS_PATH || path.resolve("browsers");
    const missing = process.env.TEST_BROWSER && path.join(root, process.env.TEST_BROWSER, "chrome", "chrome");
    exports.chromium = {
      executablePath: () => fs.existsSync("browser-installed") ? process.execPath : missing || process.execPath,
      async launch({executablePath}) {
        if (executablePath !== this.executablePath()) throw Error("wrong browser");
        if (process.env.TRACE_BROWSER) fs.writeFileSync("browser-source", __dirname);
        if (process.env.BROKEN_BROWSER) throw Error("shared library missing");
        return {
          async newPage({viewport}) {
            const sheet = viewport.height === 400;
            function fail(at) {
              if (sheet && process.env.SHEET_FAIL === at) throw Error("sheet failed " + at);
            }
            fail("create");
            return {
              on() {}, async setContent(html) { fs.writeFileSync("page.html", html); }, async goto() { fail("navigate"); }, async close() {},
              async evaluate() { return { fixes: [], warns: [], cut: [], lit: 0 }; },
              async screenshot({path}) { fail("capture"); fs.writeFileSync(path, "frame"); },
            };
          },
          async close() {},
        };
      },
    };
  `);
  put("node_modules/playwright/cli.js", "// fixture");
  put("node_modules/playwright-core/package.json", '{"name":"playwright-core"}');
  put("node_modules/playwright-core/browsers.json", '{"browsers":[{"name":"chromium","revision":"123"},{"name":"ffmpeg","revision":"456"}]}');
  put("node_modules/shiki/index.js", "exports.createHighlighter = () => {};");
  put("node_modules/shiki/dist/index.mjs", `
    export async function createHighlighter({ themes }) {
      if (!themes.includes("vitesse-dark")) throw Error("missing renderer theme");
      return {
        async loadLanguage() {},
        codeToTokens(source) {
          return { tokens: source.split("\\n").map(content => [{ content, color: "#abc123" }]) };
        },
      };
    }
  `);
  put("node_modules/kokoro-js/package.json", '{"main":"dist/kokoro.cjs"}');
  put("node_modules/kokoro-js/voices/af_heart.bin", Buffer.alloc(510 * 256 * 4, 17));
  put("node_modules/kokoro-js/voices/af_bella.bin", Buffer.alloc(510 * 256 * 4, 18));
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
        fs.writeFileSync(file, process.env.BAD_DOWNLOAD ? "corrupt" : process.env.RIVAL || "restored");
      }
      if (process.env.FAIL_VERIFY && env.cacheDir === process.cwd() + path.sep + "models" && fs.readFileSync(file, "utf8") === "restored") throw Error("failed final verification");
      const current = fs.readFileSync(file, "utf8");
      if (current === "restored" && env.cacheDir === path.resolve("models") && process.send) {
        process.send("verifying");
        await new Promise(resolve => process.once("message", resolve));
        throw Error("failed final verification");
      }
      if (current === "corrupt" || (process.env.RIVAL && current === "restored")) {
        throw Error("invalid ONNX");
      }
      return { voices: {af_heart:{}, af_bella:{}}, generate() {
        if (!process.env.SYNTH_OK) process.exit(88);
        return { save(file) { fs.writeFileSync(file, "kokoro"); } };
      } };
    }};
  `);
  put("tools.mjs", `
    import child from "node:child_process";
    import fs from "node:fs";
    import { syncBuiltinESMExports } from "node:module";
    import { EventEmitter } from "node:events";
    import path from "node:path";
    ${bareNames}${asWritten}
    if (process.env.SENTINELS) {
      for (const name of [".verify-" + process.pid + ".ffconcat", ".sapi-" + process.pid + ".json"]) {
        fs.writeFileSync(name, "existing");
      }
    }
    const rename = fs.renameSync;
    fs.renameSync = (src, dest) => {
      if (process.env.FAIL_PUBLISH && (dest === path.resolve("${weights}") || dest === path.resolve("${model}")) && !fs.existsSync("injected")) {
        fs.writeFileSync("injected", "yes");
        throw Error("publish blocked");
      }
      const live = path.resolve("${model}");
      if (process.env.INTERRUPT === "before" && src === live) process.exit(72);
      rename(src, dest);
      if (process.env.INTERRUPT === "moved" && src === live) process.exit(72);
      if (process.env.INTERRUPT === "published" && dest === live) process.exit(72);
    };
    child.execFileSync = command => {
      if (command !== "ffprobe") throw Error(command);
      const expected = Number(process.env.EXPECT_FRAMES || 900);
      return JSON.stringify({format:{duration:expected/30},streams:[{codec_type:"video",avg_frame_rate:"30/1",nb_frames:expected,pix_fmt:"yuv420p"},{codec_type:"audio"}]});
    };
    child.spawn = (command, args) => {
      if (command.startsWith("powershell")) {
        const list = args.at(-1).match(/ReadAllText\\('([^']+)'/)[1];
        const [job] = JSON.parse(fs.readFileSync(list));
        args = ["-w", job.out];
        command = "espeak";
      }
      if (command.startsWith("synthesize ")) {
        const base = command.split(/["']/)[1];
        args = ["-w", base + ".wav"];
        command = "espeak";
      }
      if (!["ffmpeg", "espeak"].includes(command)) throw Error(command);
      const proc = new EventEmitter();
      proc.stdin = { on() {}, end() {} };
      setImmediate(() => proc.emit("close", 0));
      if (args.includes("-nostats")) {
        proc.stdout = proc.stderr = new EventEmitter();
        process.nextTick(() => proc.stdout.emit("data", "All:1 ".repeat(15) + "mean_volume: -20"));
        return proc;
      }
      const bytes = process.env.WPS ? 2 * Math.round(48000 * 20 / Number(process.env.WPS)) : 2;
      const wav = Buffer.alloc(44 + bytes, 24);
      wav.write("RIFF"); wav.writeUInt32LE(wav.length - 8, 4);
      wav.write("WAVEfmt ", 8); wav.writeUInt32LE(16, 16);
      wav.writeUInt16LE(1, 20); wav.writeUInt16LE(1, 22); wav.writeUInt32LE(48000, 24);
      wav.writeUInt16LE(16, 34); wav.write("data", 36); wav.writeUInt32LE(bytes, 40);
      fs.writeFileSync(command === "ffmpeg" ? args.at(-1) : args[args.indexOf("-w") + 1], wav);
      return proc;
    };
    function checkProbeInputs(args) {
      const inputs = args.flatMap((arg, i) => arg === "-i" ? [args[i + 1]] : []);
      const [list, track] = inputs;
      const lines = fs.readFileSync(list, "utf8").split("\\n");
      if (lines[0] !== "ffconcat version 1.0" || !lines.includes("option framerate 30")) throw Error("missing PNG sequence");
      const frame = lines.find(line => line.startsWith("file ")).slice(5);
      const png = fs.readFileSync(path.resolve(path.dirname(list), frame));
      const wav = fs.readFileSync(track);
      if (png.toString("ascii", 1, 4) !== "PNG" || wav.toString("ascii", 8, 12) !== "WAVE" ||
          wav.readUInt32LE(24) !== 48000 || wav.length < 44 + 9600) throw Error("invalid probe inputs");
    }
    function missingMedia(args) {
      const missing = process.env.MISSING_MEDIA;
      if (missing === "generators") return args.some(arg => /color=|anullsrc|lavfi/.test(arg));
      if (missing === "concat") return args.includes("concat");
      if (missing === "png") return args.some(arg => arg.endsWith(".ffconcat") && fs.readFileSync(arg, "utf8").includes(".png"));
      if (missing === "wav") return args.some(arg => arg.endsWith(".wav"));
      return missing && args.some(arg => arg.includes(missing));
    }
    child.spawnSync = (command, args, options) => {
      if (["ffmpeg", "ffprobe"].includes(command) && missingMedia(args)) return {status:1};
      if (command === "ffmpeg" && args.includes("pcm_s16le")) {
        const source = fs.readFileSync(args[args.indexOf("-i") + 1]);
        const out = args.at(-1);
        const stereo = source.readUInt16LE(22) === 2;
        if (stereo && process.env.NO_PCM === "stereo") return {status:1};
        if (!out.endsWith(".wav") || args[args.indexOf("-ac") + 1] !== "1" ||
            args[args.indexOf("-ar") + 1] !== "48000" || source.readUInt32LE(24) !== (stereo ? 44100 : 24000)) return {status:1};
        if (process.env.NO_PCM === "encoder" && args.includes("pcm_s16le")) return {status:1};
        if (process.env.NO_PCM === "muxer" && out.endsWith(".wav")) return {status:1};
        if (process.env.NO_PCM === "resample" && args.includes("-ar")) return {status:1};
        const bytes = source.readUInt32LE(40) * 48000 / source.readUInt32LE(24) / source.readUInt16LE(22);
        if (process.env.NO_PCM !== "bad rate") source.writeUInt32LE(48000, 24);
        source.writeUInt16LE(1, 22);
        source.writeUInt16LE(2, 32);
        const data = Buffer.alloc(process.env.NO_PCM === "short" ? bytes / 2 : bytes, 17);
        source.writeUInt32LE(96000, 28);
        source.writeUInt32LE(36 + data.length, 4);
        source.writeUInt32LE(data.length, 40);
        fs.writeFileSync(out, Buffer.concat([source.subarray(0, 44), data]));
        return {status:0};
      }
      if (command === "ffmpeg" && args.includes("null")) {
        const source = args[args.indexOf("-i") + 1];
        if (source !== "pipe:0" && fs.readFileSync(source, "utf8") !== "video") return {status:1};
        return {status:0, stdout:"All:1", stderr:"mean_volume: -20 dB"};
      }
      if (command === "ffprobe" && args.includes("-show_entries")) {
        if (args.at(-1) !== "pipe:0" && fs.readFileSync(args.at(-1), "utf8") !== "video") return {status:1};
        const streams = [{codec_type:"video", codec_name:"h264"}, {codec_type:"audio", codec_name:"aac"}];
        if (process.env.EMPTY_AUDIO) streams.pop();
        return { status: 0, stdout: JSON.stringify({streams}) };
      }
      if (command === "ffmpeg" && args.includes("libx264")) {
        if (args.includes("pipe:1")) {
          if (args.at(-3) !== "-f" || args.at(-2) !== "mp4") return { status: 1 };
          checkProbeInputs(args);
          const unavailable = process.env.NO_X264 || args.includes(process.env.MISSING_CODEC);
          return { status: unavailable ? 1 : 0, stdout: Buffer.from("mp4") };
        }
        const out = args.at(-1);
        const list = args[args.indexOf("-i") + 1];
        if (path.basename(path.dirname(list)) === "probe") {
          checkProbeInputs(args);
          if (process.env.PROBE_ROOT && path.dirname(path.dirname(out)) !== process.env.PROBE_ROOT) throw Error("not private");
        }
        if (!args.includes("+faststart") || !out.endsWith(".mp4")) return {status:1};
        fs.writeFileSync(out, "video");
        if (process.env.NO_X264 || args.includes(process.env.MISSING_CODEC) || process.env.MISSING_CODEC === "mp4") return {status:1};
      }
      if (command.startsWith("powershell")) {
        const script = args.at(-1);
        if (script.includes(".Speak(")) fs.appendFileSync("actions", "speech ");
        if (!script.includes("SpeechSynthesizer") || process.env.NO_SYNTH) return {status:1};
        if (script.includes("Voice.Name") && process.env.NO_VOICE) return {status:1};
        return {status:0, stdout:"ready"};
      }
      if (command === process.env.MISSING_BIN) return {status:1};
      if (["ffmpeg", "ffprobe", "espeak"].includes(command)) return {status:0};
      if (command === process.execPath && args.includes("chromium")) {
        fs.appendFileSync("actions", "browser ");
        fs.writeFileSync("browser-target", options.env.PLAYWRIGHT_BROWSERS_PATH || "default");
        const marker = path.join("browsers", process.env.TEST_BROWSER ?? "", "INSTALLATION_COMPLETE");
        if (!fs.existsSync(marker)) fs.writeFileSync("browser-installed", "yes");
        return {status:0};
      }
      if (["sh", "where"].includes(command)) return {status:0};
      fs.appendFileSync("actions", command + " ");
      if (command === "npm") {
        const manifest = JSON.parse(fs.readFileSync(path.join(options.cwd, "package.json"), "utf8"));
        const sections = ["dependencies", "devDependencies", "optionalDependencies", "peerDependencies"];
        for (const section of sections) {
          if (manifest[section]?.puppeteer && !fs.existsSync(path.join(options.cwd, "node_modules/puppeteer"))) {
            fs.appendFileSync("actions", "puppeteer ");
          }
        }
        if (manifest.overrides || manifest.workspaces) fs.appendFileSync("actions", "foreign graph ");
        if (!args.includes("--ignore-scripts")) fs.appendFileSync("actions", "scripts ");
        fs.writeFileSync("npm-args", JSON.stringify(args));
        const disabled = args.includes("--ignore-scripts") || args.includes("--ignore-scripts=true");
        if (manifest.dependencies?.puppeteer && !disabled && options.env.npm_config_ignore_scripts !== "true") {
          fs.appendFileSync("actions", "Puppeteer browser ");
        }
        if (manifest.scripts?.postinstall && !disabled) fs.appendFileSync("actions", "postinstall ");
        if (process.env.TEST_ORT) {
          const settings = Object.entries(options.env).filter(([key]) =>
            /^(npm_config_)?onnxruntime[-_]node[-_]install([-_]cuda)?$/i.test(key));
          const direct = options.env.ONNXRUNTIME_NODE_INSTALL_CUDA;
          const fromNpm = options.env.npm_config_onnxruntime_node_install_cuda || process.env.TEST_ORT;
          if (settings.some(([,value]) => value !== "skip") || (direct || fromNpm) !== "skip") fs.appendFileSync("actions", "CUDA ");
          fs.writeFileSync("ort-settings", JSON.stringify({ direct, fromNpm }));
        }
        const global = !args.includes("--global=false") && (options.env.NPM_CONFIG_GLOBAL === "true" || process.env.TEST_GLOBAL);
        const prefix = args.find(arg => arg.startsWith("--prefix="))?.slice(9) || options.env.npm_config_prefix || process.env.TEST_PREFIX || ".";
        fs.writeFileSync("npm-target", path.resolve(options.cwd, prefix, global ? "lib/node_modules" : "node_modules"));
        const config = (key, fallback) => {
          const cli = args.find(arg => arg.startsWith("--" + key + "="))?.slice(key.length + 3);
          const names = Object.keys(options.env).filter(name => name.toLowerCase().replaceAll("_", "-") === "npm-config-" + key);
          const inherited = names.map(name => path.resolve(options.cwd, options.env[name]));
          return { target: path.resolve(options.cwd, cli || inherited[0] || fallback), inherited };
        };
        const cache = config("cache", "configured-cache");
        const logs = config("logs-dir", "configured-logs");
        fs.writeFileSync("npm-storage", JSON.stringify({ cache, logs }));
        const dest = fs.readFileSync("npm-target", "utf8");
        for (const name of ["playwright", "shiki", "kokoro-js"]) {
          if (!args.includes(name)) continue;
          const source = ["node_modules/" + name + ".absent", "node_modules.absent/" + name, "node_modules/" + name].find(p => fs.existsSync(p));
          if (!fs.existsSync(path.join(dest, name))) fs.cpSync(source, path.join(dest, name), {recursive:true});
        }
        for (const [name, dependency] of [["playwright", "playwright-core"], ["kokoro-js", "@huggingface"]]) {
          if (!args.includes(name)) continue;
          const source = ["node_modules.absent/", "node_modules/"].map(dir => dir + dependency).find(p => fs.existsSync(p));
          if (source && !fs.existsSync(path.join(dest, dependency))) fs.cpSync(source, path.join(dest, dependency), {recursive:true});
        }
        if (process.env.NPM_FAIL) return {status:1};
        return {status:0};
      }
      return {status:1};
    };
    syncBuiltinESMExports();
  `);
  function run(verb, extra = [], env = {}) {
    const story = [env.STORY ?? "story.json"];
    const input = { stitch: story, say: ["Hello"], speak: story, build: story, render: story };
    const defaults = extra.includes("--engine") ? [] : ["--engine", "kokoro", "--voice", "af_heart"];
    const result = spawnSync(process.execPath, ["--import", "./tools.mjs", script, verb, ...(input[verb] ?? []),
      ...defaults, ...extra], {
      cwd: root, encoding: "utf8", timeout: 15000, killSignal: "SIGKILL", env:{ ...process.env, ANIMATIC_HOME: root, PLAYWRIGHT_BROWSERS_PATH: file("browsers"), ...programs, ...env },
    });
    if (result.error) throw result.error;
    return { status: result.status, output: result.stdout + result.stderr };
  }
  function repairUntilVerification(approved) {
    return fork(script, ["setup", "--engine", "kokoro", "--voice", "af_heart", ...approved], {
      execArgv: ["--import", "./tools.mjs"], cwd: root, silent: true, timeout: 15000, killSignal: "SIGKILL",
      env: { ...process.env, ...programs, ANIMATIC_HOME: root },
    });
  }
  function earlierSample() {
    succeeds(run("say", ["--engine", "sapi"], { WPS: "80" }), /sample.wav/);
    return fs.readFileSync(file("sample.wav"));
  }
  return {
    run, put, file, programs, repairUntilVerification, earlierSample, read: name => fs.readFileSync(file(name), "utf8"), hide: (name) => fs.renameSync(file(name), file(name + ".absent")),
    rates: () => fs.existsSync(file("rates")) ? Object.assign({}, ...fs.readdirSync(file("rates")).map(n => JSON.parse(fs.readFileSync(file("rates/" + n))))) : {},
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

export { approval, fixture, model, stopped, succeeds, weights };
