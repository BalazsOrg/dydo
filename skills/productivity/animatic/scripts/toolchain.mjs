import { spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import fs from "node:fs";
import { createRequire } from "node:module";
import os from "node:os";
import path from "node:path";
import { pathToFileURL } from "node:url";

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

function checkVideoTools() {
  checkBinaries(["ffmpeg", "ffprobe"]);
  // Exercise the stitcher's encoder with one 16x16 YUV frame entirely in memory.
  const result = spawnSync("ffmpeg", [
    "-v", "error", "-f", "rawvideo", "-pix_fmt", "yuv420p", "-s", "16x16", "-i", "pipe:0",
    "-frames:v", "1", "-c:v", "libx264", "-f", "null", "-",
  ], { input: Buffer.alloc(384) });
  if (result.status !== 0) die("ffmpeg cannot encode video with libx264. Ask before changing ffmpeg.");
}

function install(cmd, args, env = process.env) {
  const cwd = cmd === "npm" ? HOME : process.cwd();
  const result = spawnSync(cmd, args, { cwd, env, stdio: "inherit", shell: process.platform === "win32" && cmd === "npm" });
  if (result.status !== 0) die(`${cmd} failed in ${cwd}`);
}

function requireApproval(step, problem, change, inputs = []) {
  const id = step + "-" + sha(JSON.stringify([HOME, problem, change, inputs]));
  if (verb === "setup" && flags.approved === id && !flags.force) return;
  const instruction = verb === "check"
    ? `Ask for direct approval for this step only. After approval run setup --approved ${id} with the same flags.`
    : "Run check and obtain approval for the reported step.";
  die(`${problem}. ${change}. ${instruction}`);
}

function installPackages(wanted, missing) {
  const inputs = ["package.json", "package-lock.json", "npm-shrinkwrap.json"].map(name => {
    const file = path.join(HOME, name);
    return fs.existsSync(file) ? sha(fs.readFileSync(file)) : null;
  });
  requireApproval("packages", `Missing or unusable: ${missing.join(", ")}`,
    `npm will install or update ${wanted.join(", ")} and dependencies in ${HOME}, including changes to reconcile package.json. A Playwright update may require a separate Chromium install`, inputs);
  if (effectiveHome(HOME) !== HOME) die("npm destination changed. Run check again.");
  fs.mkdirSync(HOME, { recursive: true });
  const manifest = path.join(HOME, "package.json");
  if (!fs.existsSync(manifest)) fs.writeFileSync(manifest, JSON.stringify({ name: "animatic-deps", private: true }));
  const env = { ...process.env, PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD: "1" };
  for (const key of Object.keys(env)) {
    if (/^npm_config_(global|prefix|location|workspaces?)$/i.test(key)) delete env[key];
  }
  install("npm", ["install", "--prefix=.", "--global=false", "--location=project", "--workspaces=false",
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

async function checkBrowser() {
  const executable = chromium().executablePath();
  const missing = !isFile(executable, fs.constants.X_OK);
  if (missing) {
    requireApproval("browser", `Chromium unavailable at ${executable}`,
      "Playwright will install Chromium and its supporting binaries in its browser cache");
    install(process.execPath, [path.join(modules, "playwright", "cli.js"), "install", "chromium"]);
  }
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

function checkDestination(destination) {
  for (const dir of [path.dirname(destination), destination, path.join(destination, "onnx")]) {
    const stat = fs.lstatSync(dir, { throwIfNoEntry: false });
    if (stat && !stat.isDirectory()) throw Error(`expected a model directory at ${dir}`);
  }
  for (const name of modelFiles) {
    const file = path.join(destination, name);
    const stat = fs.lstatSync(file, { throwIfNoEntry: false });
    if (stat && !stat.isFile()) throw Error(`expected a model file at ${file}`);
  }
}

async function promoteModel(incoming, destination, previous) {
  const replacing = fs.existsSync(destination);
  if (replacing) fs.renameSync(destination, previous);
  let published = false;
  try {
    fs.renameSync(incoming, destination);
    published = true;
    return await localModel(models);
  } catch (error) {
    if (published) fs.renameSync(destination, incoming);
    if (replacing) fs.renameSync(previous, destination);
    throw error;
  }
}

async function replaceModel() {
  const destination = path.join(models, KOKORO_MODEL);
  checkDestination(destination);
  fs.mkdirSync(path.dirname(destination), { recursive: true });
  // mkdir is exclusive across processes. Only the owner releases the lock,
  // after final verification, rollback and staging cleanup have settled.
  const lock = path.join(models, ".kokoro-repair.lock");
  try {
    fs.mkdirSync(lock);
  } catch (error) {
    if (error.code === "EEXIST") throw Error(`Kokoro model repair already in progress or interrupted at ${lock}`);
    throw error;
  }
  try {
    return await stageModel(destination);
  } finally {
    fs.rmdirSync(lock);
  }
}

async function stageModel(destination) {
  const staging = fs.mkdtempSync(path.join(models, ".kokoro-"));
  const previous = path.join(staging, "previous");
  let verified = false;
  try {
    await loadModel(staging, true);
    const incoming = path.join(staging, KOKORO_MODEL);
    checkDestination(destination);
    if (fs.existsSync(destination)) {
      const managed = new Set(modelFiles.map(name => path.join(destination, name)));
      fs.cpSync(destination, incoming, {
        recursive: true, verbatimSymlinks: true, filter: source => !managed.has(source),
      });
    }
    await localModel(staging);
    const result = await promoteModel(incoming, destination, previous);
    verified = true;
    return result;
  } finally {
    if (verified || !fs.existsSync(previous)) fs.rmSync(staging, { recursive: true, force: true });
    else console.error(`Previous model retained at ${previous}`);
  }
}

let kokoro;
async function prepareVoice() {
  try {
    kokoro = await localModel(models);
  } catch (error) {
    requireApproval("model", `Kokoro model for ${voice} unavailable: ${error.message}`,
      `Download and replace the q8 weights, tokenizer and configuration in ${path.join(models, KOKORO_MODEL)} (about 90 MB)`);
    try {
      kokoro = await replaceModel();
      return "Kokoro";
    } catch (failure) {
      die(`Kokoro model repair failed: ${failure.message}`);
    }
  }
}

async function prepare({ frames = true, speech = true } = {}) {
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
