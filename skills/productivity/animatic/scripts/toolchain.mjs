import { spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import fs from "node:fs";
import { createRequire } from "node:module";
import os from "node:os";
import path from "node:path";
import { pathToFileURL } from "node:url";

const HOME = path.resolve(process.env.ANIMATIC_HOME ?? path.join(os.homedir(), ".cache", "animatic"));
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

function isFile(file, mode = fs.constants.R_OK) {
  try {
    fs.accessSync(file, mode);
    const stat = fs.statSync(file);
    return stat.isFile() && stat.size > 0;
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
  if (engine === "sapi") {
    const shell = process.platform === "win32" ? "powershell" : "powershell.exe";
    const script = "Add-Type -AssemblyName System.Speech; (New-Object System.Speech.Synthesis.SpeechSynthesizer).GetInstalledVoices() | ForEach-Object { $_.VoiceInfo.Name }";
    const voices = spawnSync(shell, ["-NoProfile", "-NonInteractive", "-Command", script], { encoding: "utf8" });
    return voices.stdout?.split(/\r?\n/).includes(name);
  }
  return spawnSync(engine, ["--stdout", "-v", name, ""], { stdio: "ignore" }).status === 0;
}

function checkSystem() {
  const missing = ["ffmpeg", "ffprobe"].filter(bin => spawnSync(bin, ["-version"], { stdio: "ignore" }).status !== 0);
  if (missing.length) die(`missing ${missing.join(", ")} on PATH. Ask before installing ffmpeg.`);
  if (flags.css !== undefined && !isFile(path.resolve(String(flags.css)))) die(`cannot read --css ${flags.css}`);
  const command = flags["tts-command"];
  if (command !== undefined) return checkCommand(command);
  const engine = engineName();
  if (engine === "kokoro") return;
  const sapi = process.platform === "win32" ? "powershell" : "powershell.exe";
  if (!onPath(engine === "sapi" ? sapi : engine)) die(`voice engine unavailable: ${engine}`);
  if (flags.voice !== undefined && !checkNativeVoice(engine)) die(`voice unavailable: ${flags.voice}`);
}

function install(cmd, args) {
  const result = spawnSync(cmd, args, { cwd: HOME, stdio: "inherit", shell: process.platform === "win32" && cmd === "npm" });
  if (result.status !== 0) die(`${cmd} failed in ${HOME}`);
}

async function packages(approved, force) {
  const wanted = ["playwright", "shiki"];
  if (useKokoro()) wanted.push("kokoro-js");
  const missing = (await Promise.all(wanted.map(packageProblem))).filter(Boolean);
  if (!missing.length && !force) return;
  if (!approved) die(`Missing or unusable: ${missing.join(", ") || "forced update"}. Ask for approval before setup. npm may install or update ${wanted.join(", ")} in ${HOME}.`);
  fs.mkdirSync(HOME, { recursive: true });
  const manifest = path.join(HOME, "package.json");
  if (!fs.existsSync(manifest)) fs.writeFileSync(manifest, JSON.stringify({ name: "animatic-deps", private: true }));
  install("npm", ["install", "--no-fund", "--no-audit", ...wanted]);
  const problems = (await Promise.all(wanted.map(packageProblem))).filter(Boolean);
  if (problems.length) die(`Still unavailable after npm install: ${problems.join(", ")}`);
}

function browser(approved, force) {
  const executable = chromium().executablePath();
  if (force || !isFile(executable, fs.constants.X_OK)) {
    if (!approved) die(`Chromium needs installation at ${executable}. Ask for approval before setup.`);
    install(process.execPath, [path.join(modules, "playwright", "cli.js"), "install", "chromium"]);
    if (!isFile(executable, fs.constants.X_OK)) die(`Chromium still unavailable at ${executable}`);
  }
}

async function loadModel(download) {
  const entry = local("kokoro-js");
  const { env } = createRequire(entry)("@huggingface/transformers");
  env.cacheDir = models;
  env.localModelPath = models;
  env.useFSCache = download;
  env.allowRemoteModels = download;
  const { KokoroTTS } = deps(entry);
  return KokoroTTS.from_pretrained(KOKORO_MODEL, { dtype: "q8", device: "cpu" });
}

let kokoro;
async function prepareVoice(approved) {
  const files = ["config.json", "tokenizer.json", "tokenizer_config.json", "onnx/model_quantized.onnx"];
  const absent = () => files.filter(name => !isFile(path.join(models, KOKORO_MODEL, name)));
  try {
    if (approved && absent().length) await loadModel(true);
    const missing = absent();
    if (missing.length) throw Error(`missing ${missing.join(", ")}`);
    kokoro = await loadModel(false);
    if (!Object.hasOwn(kokoro.voices, voice)) die(`unknown Kokoro voice "${voice}"`);
  } catch (error) {
    die(`Kokoro model for ${voice} unavailable in ${models}: ${error.message}. Ask for approval before setup downloads or repairs the model.`);
  }
}

async function prepare() {
  const approved = verb === "setup" && flags.approved === true;
  const force = verb === "setup" && !!flags.force;
  checkSystem();
  await packages(approved, force);
  browser(approved, force);
  if (useKokoro()) await prepareVoice(approved);
  if (verb === "setup" && !approved) die("Run check first. Only run setup --approved with direct user approval.");
}

export {
  HOME, SR, KOKORO_VOICE, die, verb, flags, storyboardArg, sha,
  isWSL, ENGINES, engineName, ttsKey, prepare, chromium, kokoro,
};
