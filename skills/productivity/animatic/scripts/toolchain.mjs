import { spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import fs from "node:fs";
import { createRequire } from "node:module";
import os from "node:os";
import path from "node:path";
import { pathToFileURL } from "node:url";
import { prepareModel } from "./model-repair.mjs";

// Resolve the existing part without creating a cache on first check. Keep this
// same physical path for module resolution, approval and the installer cwd.
function effectiveHome(dir) {
  const absent = [];
  while (!fs.lstatSync(dir, { throwIfNoEntry: false })) {
    absent.unshift(path.basename(dir));
    const parent = path.dirname(dir);
    if (parent === dir) throw Error(`unavailable cache root: ${dir}`);
    dir = parent;
  }
  return path.join(fs.realpathSync.native(dir), ...absent);
}

const HOME = effectiveHome(path.resolve(process.env.ANIMATIC_HOME ?? path.join(os.homedir(), ".cache", "animatic")));
const SR = 48000;
const KOKORO_VOICE = "af_heart";
const KOKORO_MODEL = "onnx-community/Kokoro-82M-v1.0-ONNX";

const die = (message, code = 1) => {
  console.error(`animatic: ${message}`);
  process.exit(code);
};

// ---------------------------------------------------------------- arguments

const [verb, ...rest] = process.argv.slice(2);
const flags = Object.create(null);
let storyboardArg;
for (let i = 0; i < rest.length; i++) {
  if (!rest[i].startsWith("-")) {
    storyboardArg ??= rest[i];
    continue;
  }
  const key = rest[i].replace(/^-+/, "");
  const next = rest[i + 1];
  if (next === undefined || (next.startsWith("-") && !/^-\d/.test(next))) flags[key] = true;
  else flags[key] = rest[++i];
}

const sha = (s) => createHash("sha1").update(s).digest("hex").slice(0, 16);

// The machine's own voice first; Kokoro only where there is none.
const isWSL = () => process.platform === "linux" && /microsoft/i.test(fs.readFileSync("/proc/version", "utf8"));
const onPath = (bin) =>
  process.platform === "win32"
    ? spawnSync("where", [bin], { stdio: "ignore" }).status === 0
    : spawnSync("sh", ["-c", 'command -v "$1"', "sh", bin], { stdio: "ignore" }).status === 0;

const detectEngine = () => {
  if (process.platform === "darwin" && onPath("say")) return "say";
  if (process.platform === "win32") return "sapi";
  if (isWSL() && onPath("powershell.exe")) return "sapi";
  if (onPath("espeak-ng")) return "espeak-ng";
  if (onPath("espeak")) return "espeak";
  return "kokoro";
};

const ENGINES = {
  say: "macOS built-in voice (say)",
  sapi: "Windows built-in voice (SAPI, via PowerShell)",
  "espeak-ng": "espeak-ng",
  espeak: "espeak",
  kokoro: "Kokoro, a local model",
};

const engineName = () => {
  const e = String(flags.engine ?? detectEngine());
  if (!Object.hasOwn(ENGINES, e)) die(`unknown --engine ${e}; use one of ${Object.keys(ENGINES).join(", ")}, or --tts-command`);
  return e;
};

const ttsKey = () => (flags["tts-command"] ? `cmd:${flags["tts-command"]}` : `${engineName()}:${flags.voice ?? ""}`);

const deps = createRequire(path.join(HOME, "package.json"));
const modules = path.join(HOME, "node_modules");
const models = path.join(HOME, "models");
const voice = String(flags.voice ?? KOKORO_VOICE);
const useKokoro = () => !flags["tts-command"] && engineName() === "kokoro";

function isFile(file, mode = fs.constants.R_OK, minBytes = 1) {
  try {
    fs.accessSync(file, mode);
    const stat = fs.statSync(file);
    return stat.isFile() && stat.size >= minBytes;
  } catch {
    return false;
  }
}

function local(name) {
  const resolved = deps.resolve(name);
  if (!resolved.startsWith(modules + path.sep)) throw Error(`missing local ${name}`);
  return resolved;
}

function chromium() {
  return deps(local("playwright")).chromium;
}

async function packageProblem(name) {
  try {
    const entry = local(name);
    if (name === "playwright") chromium().executablePath();
    if (name === "shiki") {
      const shiki = await import(pathToFileURL(path.join(modules, name, "dist/index.mjs")));
      if (typeof shiki.createHighlighter !== "function") return name;
    }
    if (name === "kokoro-js") {
      if (!/^[a-z]{2}_[a-z0-9_]+$/.test(voice)) die(`invalid Kokoro voice "${voice}"`);
      if (!isFile(path.resolve(path.dirname(entry), "../voices", voice + ".bin"))) {
        return `kokoro-js voice "${voice}" (check the name or restore the package)`;
      }
      if (!deps(entry).KokoroTTS) return name;
    }
  } catch {
    return name;
  }
}

function firstArgument(text) {
  return text.trim().match(/^(?:"([^"]+)"|'([^']+)'|(\S+))/)?.slice(1).find(Boolean);
}

function checkCommand(command) {
  const bin = typeof command === "string" && firstArgument(command);
  if (!bin) die("missing --tts-command");
  const name = path.basename(bin).toLowerCase().replace(/\.(exe|cmd)$/, "");
  if (["npx", "npm", "pnpm", "yarn", "bunx", "uvx", "pipx"].includes(name)) {
    die("use an installed voice executable instead of an on-demand installer");
  }
  if (!onPath(bin)) die(`voice command unavailable: ${bin}`);
  if (name === "piper") {
    const model = firstArgument(command.split(/\s(?:--model|-m)(?:=|\s+)/)[1] ?? "");
    const file = model?.replace(/^~\//, () => os.homedir() + path.sep);
    if (!file || !isFile(file)) die(`Piper requires a local --model file: ${model ?? "missing"}`);
  }
}

function checkNativeVoice(engine) {
  const name = String(flags.voice);
  if (engine === "say") {
    const voices = spawnSync("say", ["-v", "?"], { encoding: "utf8" });
    return voices.stdout?.split("\n").some(line => line.startsWith(name + " "));
  }
  return spawnSync(engine, ["--stdout", "-v", name, ""], { stdio: "ignore" }).status === 0;
}

function checkSapi(shell) {
  // Pass the name as data, including when WSL starts Windows PowerShell.
  const env = { ...process.env, ANIMATIC_SAPI_VOICE: String(flags.voice ?? "") };
  if (isWSL()) env.WSLENV = [env.WSLENV, "ANIMATIC_SAPI_VOICE"].filter(Boolean).join(":");
  const script = [
    "$ErrorActionPreference = 'Stop'",
    "Add-Type -AssemblyName System.Speech",
    "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer",
    "try {",
    "  $name = $env:ANIMATIC_SAPI_VOICE",
    "  if ($name) { $s.SelectVoice($name) }",
    "  $selected = $s.Voice.Name",
    "  if (!$selected -or ($name -and $selected -ne $name)) { throw 'No selected voice' }",
    "  $enabled = $s.GetInstalledVoices() | Where-Object { $_.Enabled -and $_.VoiceInfo.Name -eq $selected }",
    "  if (!$enabled) { throw 'Selected voice unavailable' }",
    "} finally { $s.Dispose() }",
  ].join("\n");
  const result = spawnSync(shell, ["-NoProfile", "-NonInteractive", "-Command", script], {
    stdio: "ignore", env,
  });
  if (result.status !== 0) die(`SAPI synthesizer or voice unavailable: ${flags.voice ?? "default"}`);
}

function checkSpeech() {
  const command = flags["tts-command"];
  if (command !== undefined) return checkCommand(command);
  const engine = engineName();
  if (engine === "kokoro") return;
  const sapi = process.platform === "win32" ? "powershell" : "powershell.exe";
  if (!onPath(engine === "sapi" ? sapi : engine)) die(`voice engine unavailable: ${engine}`);
  if (engine === "sapi") return checkSapi(sapi);
  if (flags.voice !== undefined && !checkNativeVoice(engine)) die(`voice unavailable: ${flags.voice}`);
}

function checkBinaries(bins) {
  const missing = bins.filter(bin => spawnSync(bin, ["-version"], { stdio: "ignore" }).status !== 0);
  if (missing.length) die(`missing ${missing.join(", ")} on PATH. Ask before installing ffmpeg.`);
}

function canMuxVideo() {
  // Pipe a short fragmented MP4 to ffprobe. Nothing is written to disk.
  const movie = spawnSync("ffmpeg", [
    "-v", "error", "-filter_complex", "color=size=16x16:rate=30:duration=0.1[v];anullsrc=r=48000:cl=mono:d=0.1[a]",
    "-map", "[v]", "-map", "[a]", "-c:v", "libx264", "-pix_fmt", "yuv420p",
    "-c:a", "aac", "-movflags", "frag_keyframe+empty_moov", "-f", "mp4", "pipe:1",
  ]);
  if (movie.status !== 0 || !movie.stdout?.length) return false;
  const probe = spawnSync("ffprobe", [
    "-v", "error", "-show_entries", "stream=codec_type,codec_name", "-of", "json", "pipe:0",
  ], { input: movie.stdout, encoding: "utf8" });
  if (probe.status !== 0) return false;
  try {
    const { streams } = JSON.parse(probe.stdout);
    return streams.some(s => s.codec_type === "video" && s.codec_name === "h264")
      && streams.some(s => s.codec_type === "audio" && s.codec_name === "aac");
  } catch {
    return false;
  }
}

function checkVideoTools() {
  checkBinaries(["ffmpeg", "ffprobe"]);
  if (!canMuxVideo()) die("Cannot verify libx264 and AAC in MP4. Ask before changing ffmpeg.");
}

function install(cmd, args, env = process.env) {
  const cwd = cmd === "npm" ? HOME : process.cwd();
  const result = spawnSync(cmd, args, { cwd, env, stdio: "inherit", shell: process.platform === "win32" && cmd === "npm" });
  if (result.status !== 0) die(`${cmd} failed in ${cwd}`);
}

function selectedStage() {
  if (verb === "say" || verb === "speak") return "speech";
  if (verb === "render") return "render";
  if (verb === "check" || verb === "setup") {
    if (flags.stage !== undefined && !["speech", "render"].includes(flags.stage)) die("use --stage speech or --stage render");
    return flags.stage;
  }
}

const stage = selectedStage();

function requireApproval(step, problem, change, inputs = []) {
  const id = step + "-" + sha(JSON.stringify([HOME, stage, problem, change, inputs]));
  if (verb === "setup" && flags.approved === id && !flags.force) return;
  const instruction = verb === "check"
    ? `Ask for direct approval for this step only. After approval run setup --approved ${id} with the same flags.`
    : `Run check${stage ? " --stage " + stage : ""} and obtain approval for the reported step.`;
  die(`${problem}. ${change}. ${instruction}`);
}

// npm writes nested content, index and log paths. Stop before setup if any
// part of this dedicated cache redirects those writes outside the project.
function checkNpmCache(cache) {
  const stat = fs.lstatSync(cache, { throwIfNoEntry: false });
  if (!stat) return;
  if (!stat.isDirectory()) die(`Invalid npm cache destination at ${cache}`);
  const pending = [cache];
  while (pending.length) {
    const dir = pending.pop();
    for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
      const file = path.join(dir, entry.name);
      if (entry.isSymbolicLink()) die(`Redirected npm cache destination at ${file}`);
      if (entry.isDirectory()) pending.push(file);
    }
  }
}

function installPackages(wanted, missing) {
  const cache = path.join(HOME, ".npm-cache");
  const logs = path.join(cache, "_logs");
  checkNpmCache(cache);
  const manifests = ["package.json", "package-lock.json", "npm-shrinkwrap.json"];
  for (const name of ["node_modules", ...manifests]) {
    const file = path.join(HOME, name);
    if (fs.lstatSync(file, { throwIfNoEntry: false })?.isSymbolicLink()) die(`Redirected npm destination at ${file}`);
  }
  const inputs = manifests.map(name => {
    const file = path.join(HOME, name);
    return fs.existsSync(file) ? sha(fs.readFileSync(file)) : null;
  });
  requireApproval("packages", `Missing or unusable: ${missing.join(", ")}`,
    `npm will install or update ${wanted.join(", ")} and dependencies in ${HOME}, including changes to reconcile package.json. npm will cache downloads in ${cache} and write logs in ${logs}. A Playwright update may require a separate Chromium install`, inputs);
  if (effectiveHome(HOME) !== HOME) die("npm destination changed. Run check again.");
  fs.mkdirSync(HOME, { recursive: true });
  const manifest = path.join(HOME, "package.json");
  if (!fs.existsSync(manifest)) fs.writeFileSync(manifest, JSON.stringify({ name: "animatic-deps", private: true }));
  const env = { ...process.env, PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD: "1" };
  for (const key of Object.keys(env)) {
    if (/^npm_config_(global|prefix|location|workspaces?|cache|logs[-_]?dir)$/i.test(key)) delete env[key];
  }
  // Pin the child's defaults too. CLI options take precedence over npmrc
  // and resolve from HOME without interpolating paths into a Windows shell.
  env.npm_config_cache = cache;
  env.npm_config_logs_dir = logs;
  install("npm", ["install", "--cache=./.npm-cache", "--logs-dir=./.npm-cache/_logs", "--prefix=.", "--global=false", "--location=project", "--workspaces=false",
    "--no-fund", "--no-audit", ...wanted], env);
  return "npm";
}

async function launchBrowser() {
  const launcher = chromium();
  const executablePath = launcher.executablePath();
  try {
    return await launcher.launch({ executablePath });
  } catch (error) {
    die(`Chromium failed to start at ${executablePath}: ${error.message}`);
  }
}

// Playwright puts Chromium and the supporting revisions under one registry
// directory. Derive it from the selected executable, including local installs.
function browserDestination(executable) {
  if (!path.isAbsolute(executable)) throw Error("expected an absolute executable");
  let bundle = path.dirname(executable);
  while (!/^chromium(?:_[\w-]+)?-\d+$/.test(path.basename(bundle))) {
    const parent = path.dirname(bundle);
    if (parent === bundle) throw Error("unrecognized Chromium revision directory");
    bundle = parent;
  }
  const registry = path.dirname(bundle);
  const root = effectiveHome(registry);
  const expected = path.join(root, path.relative(registry, executable));
  if (effectiveHome(executable) !== expected) throw Error("redirected Chromium executable");
  if (fs.existsSync(root)) {
    const links = fs.readdirSync(root, { withFileTypes: true }).filter(e => e.isSymbolicLink());
    if (links.length) throw Error(`redirected browser cache entry ${links[0].name}`);
  }
  const core = createRequire(local("playwright")).resolve("playwright-core/package.json");
  const metadata = fs.readFileSync(path.join(path.dirname(core), "browsers.json"));
  const { browsers } = JSON.parse(metadata);
  if (!Array.isArray(browsers) || !browsers.some(b => b.name === "chromium")) throw Error("missing browser revisions");
  return { root, expected, revision: sha(metadata) };
}

function installBrowser(executable) {
  let target;
  try {
    target = browserDestination(executable);
  } catch (error) {
    die(`Cannot establish the Chromium installation destination: ${error.message}`);
  }
  const { root, expected, revision } = target;
  requireApproval("browser", `Chromium unavailable at ${expected}`,
    `Playwright will install Chromium and its supporting binaries (including FFmpeg and the headless shell) under ${root}`, [revision]);
  install(process.execPath, [path.join(modules, "playwright", "cli.js"), "install", "chromium"], {
    ...process.env, PLAYWRIGHT_BROWSERS_PATH: root, PLAYWRIGHT_SKIP_BROWSER_GC: "1",
  });
}

async function checkBrowser() {
  const executable = chromium().executablePath();
  const missing = !isFile(executable, fs.constants.X_OK);
  if (missing) installBrowser(executable);
  if (verb === "check" || verb === "setup") {
    const browser = await launchBrowser();
    await browser.close();
  }
  return missing;
}

const modelFiles = ["config.json", "tokenizer.json", "tokenizer_config.json", "onnx/model_quantized.onnx"];

async function loadModel(root, download = false) {
  const entry = local("kokoro-js");
  const { env } = createRequire(entry)("@huggingface/transformers");
  env.cacheDir = root;
  env.localModelPath = root;
  env.useFSCache = download;
  env.allowRemoteModels = download;
  const { KokoroTTS } = deps(entry);
  return KokoroTTS.from_pretrained(KOKORO_MODEL, { dtype: "q8", device: "cpu" });
}

async function localModel(root) {
  const missing = modelFiles.filter(name => !isFile(path.join(root, KOKORO_MODEL, name)));
  if (missing.length) throw Error(`missing ${missing.join(", ")}`);
  const model = await loadModel(root);
  if (!Object.hasOwn(model.voices, voice)) throw Error(`unknown Kokoro voice "${voice}"`);
  return model;
}

let kokoro;
async function prepareVoice() {
  try {
    const result = await prepareModel({
      root: effectiveHome(models), id: KOKORO_MODEL, files: modelFiles, voice,
      approve: requireApproval, verify: localModel, download: root => loadModel(root, true),
    });
    kokoro = result.model;
    return result.step;
  } catch (error) {
    die(`Kokoro model repair failed: ${error.message}`);
  }
}

async function prepare() {
  const frames = stage !== "speech";
  const speech = stage !== "render";
  const wanted = [];
  if (frames) {
    if (flags.css !== undefined && !isFile(path.resolve(String(flags.css)), fs.constants.R_OK, 0)) die(`cannot read --css ${flags.css}`);
    wanted.push("playwright");
    if (speech) wanted.push("shiki");
  }
  if (speech) {
    checkSpeech();
    if (frames) checkVideoTools();
    else if (flags["tts-command"] || engineName() !== "sapi") checkBinaries(["ffmpeg"]);
    if (useKokoro()) wanted.push("kokoro-js");
  }
  const missing = (await Promise.all(wanted.map(packageProblem))).filter(Boolean);
  if (missing.length) return installPackages(wanted, missing);
  if (frames && await checkBrowser()) return "Chromium";
  if (speech && useKokoro()) return prepareVoice();
}

export {
  HOME, SR, KOKORO_VOICE, die, verb, flags, storyboardArg, sha,
  isWSL, ENGINES, engineName, ttsKey, prepare, launchBrowser, kokoro,
};
