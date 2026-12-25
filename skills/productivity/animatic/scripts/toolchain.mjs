import { spawnSync } from "node:child_process";
import { createHash } from "node:crypto";
import fs from "node:fs";
import { createRequire } from "node:module";
import os from "node:os";
import path from "node:path";
import v8 from "node:v8";
import { packageProjects, local, packageProblem, isFile, voiceProblem } from "./packages.mjs";
import { prepareModel } from "./model-repair.mjs";
import { checkMedia, checkConversion, launchForThisRun } from "./media.mjs";
import { fillCommand, onPath, program } from "./programs.mjs";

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
const KOKORO_VOICE = "af_heart";
const KOKORO_MODEL = "onnx-community/Kokoro-82M-v1.0-ONNX";

// Node 26 can hang for ever in process.exit: a thread compiling baseline code waits for a garbage collection that
// only the exiting main thread could run. So that code is compiled on the main thread.
v8.setFlagsFromString("--no-concurrent-sparkplug");

const die = (message, code = 1) => {
  console.error(`animatic: ${message}`);
  process.exit(code);
};

process.on("uncaughtException", error => {
  die([error, error?.errors ?? []].flat().map(cause => cause?.message ?? String(cause)).join("\n"));
});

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
const projects = packageProjects(HOME);
const packageHome = name => projects.roots.get(name)?.dir ?? HOME;
const modules = name => path.join(packageHome(name), "node_modules");
const models = path.join(HOME, "models");
const voice = String(flags.voice ?? KOKORO_VOICE);
const useKokoro = () => !flags["tts-command"] && engineName() === "kokoro";

function chromium() {
  return deps(local("playwright", packageHome("playwright"))).chromium;
}

function substitute(text) {
  return text.replace(/\\[$`"\\]|\$(?:\w+|\{\w+\})/g,
    match => match.startsWith("\\") ? match.slice(1) : process.env[match.replace(/\W/g, "")] ?? "");
}

function wordPart([part, , single, double, escaped], first) {
  if (single !== undefined || escaped !== undefined) return single ?? escaped;
  if (double !== undefined) return substitute(double);
  return substitute(first ? part.replace(/^~(?=\/)/, () => os.homedir()) : part);
}

function shellWords(command) {
  const text = process.platform === "win32" ? command.replaceAll("\\", "\\\\") : command;
  const words = [];
  let word;
  for (const match of text.matchAll(/([\s|&;<>()]+)|'([^']*)'|"((?:\\.|[^"\\])*)"|\\(.)|[^\s|&;<>()'"\\]+|./gs)) {
    if (match[1] !== undefined) {
      word = undefined;
      continue;
    }
    if (!word) words.push(word = { value: "", assignment: /^\w+=/.test(match[0]) });
    word.value += wordPart(match, word.value === "");
  }
  return words;
}

function piperModel(words) {
  const at = words.findIndex(({ value }) => /^(--model|-m)(=|$)/.test(value));
  if (at < 0) return undefined;
  const [, inline] = words[at].value.match(/^[^=]+=(.*)$/s) ?? [];
  return inline ?? words[at + 1]?.value;
}

function checkCommand(command) {
  const words = typeof command === "string" ? shellWords(command) : [];
  const bin = words.find(word => !word.assignment)?.value;
  if (!bin) die("missing --tts-command");
  // Filled with nothing, a placeholder that would not be held is refused before anything is voiced.
  try {
    fillCommand(command, { out: "", text: "" });
  } catch (error) {
    die(error.message);
  }
  const name = path.basename(bin).toLowerCase().replace(/\.(exe|cmd)$/, "");
  if (["npx", "npm", "pnpm", "yarn", "bunx", "uvx", "pipx"].includes(name)) {
    die("use an installed voice executable instead of an on-demand installer");
  }
  if (!onPath(bin)) die(`voice command unavailable: ${bin}`);
  if (name === "piper") {
    const model = piperModel(words);
    if (!model || !isFile(model)) die(`Piper requires a local --model file: ${model ?? "missing"}`);
  }
}

function checkNativeVoice(engine) {
  const name = String(flags.voice);
  if (engine === "say") {
    const voices = spawnSync(program("say"), ["-v", "?"], { encoding: "utf8" });
    return voices.stdout?.split("\n").some(line => line.startsWith(name + " "));
  }
  return spawnSync(program(engine), ["--stdout", "-v", name, ""], { stdio: "ignore" }).status === 0;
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
  const result = spawnSync(program(shell), ["-NoProfile", "-NonInteractive", "-Command", script], {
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

function answers(bin) {
  try {
    return spawnSync(program(bin), ["-version"], { stdio: "ignore" }).status === 0;
  } catch {
    return false;
  }
}

function checkBinaries(bins) {
  const missing = bins.filter(bin => !answers(bin));
  if (missing.length) die(`missing ${missing.join(", ")} on PATH. Ask before installing ffmpeg.`);
}

async function checkVideoTools() {
  checkBinaries(["ffmpeg", "ffprobe"]);
  const problem = await checkMedia();
  if (problem) die(`${problem}. Ask before changing ffmpeg.`);
}

function install(cmd, args, env = process.env) {
  const cwd = cmd === "npm" ? projects.destination : process.cwd();
  const result = spawnSync(cmd, args, { cwd, env, stdio: "inherit", shell: process.platform === "win32" && cmd === "npm" });
  if (result.status !== 0) die(`${cmd} failed in ${cwd}`);
}

function selectedStage() {
  if (verb === "say" || verb === "speak") return "speech";
  if (verb === "render" || verb === "screenshot") return "render";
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

// Keep both generations of the ONNX Runtime installer on the CPU path, even
// when a caller changes its npm settings between check and setup.
function cpuInstallEnv() {
  const env = { ...process.env, PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD: "1" };
  for (const key of Object.keys(env)) {
    if (/^npm_config_(global|prefix|location|workspaces?|cache|logs[-_]?dir|ignore[-_]?scripts|dry[-_]?run|package[-_]?lock[-_]?only)$/i.test(key)
      || /^(npm_config_)?onnxruntime[-_]node[-_]install([-_]cuda)?$/i.test(key)) delete env[key];
  }
  env.ONNXRUNTIME_NODE_INSTALL = env.npm_config_onnxruntime_node_install = "skip";
  env.ONNXRUNTIME_NODE_INSTALL_CUDA = env.npm_config_onnxruntime_node_install_cuda = "skip";
  return env;
}

async function installPackages(wanted, missing) {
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
  const { destination } = projects;
  requireApproval("packages", `Missing or unusable: ${missing.join(", ")}`,
    `npm will install ${wanted.join(", ")} and their dependencies in a new project at ${destination}. Existing package trees will stay in place. Package lifecycle scripts are disabled. CPU setup will skip ONNX Runtime CUDA downloads. npm will cache downloads in ${cache} and write logs in ${logs}. A Playwright update may require a separate Chromium install`, inputs);
  if (effectiveHome(HOME) !== HOME) die("npm destination changed. Run check again.");
  fs.mkdirSync(HOME, { recursive: true });
  // Exclusive creation prevents a different manifest or lockfile from entering
  // the approved install, including when another setup claims the same name.
  fs.mkdirSync(destination);
  fs.writeFileSync(path.join(destination, "package.json"), '{"name":"animatic-deps","private":true}', { flag: "wx" });
  const env = cpuInstallEnv();
  // Pin the child's defaults too. CLI options take precedence over npmrc
  // and resolve from this project without shell interpolation on Windows.
  env.npm_config_ignore_scripts = "true";
  env.npm_config_cache = cache;
  env.npm_config_logs_dir = logs;
  install("npm", ["install", "--ignore-scripts", "--cache=../.npm-cache", "--logs-dir=../.npm-cache/_logs", "--prefix=.", "--global=false", "--location=project", "--workspaces=false",
    "--dry-run=false", "--package-lock-only=false", "--no-fund", "--no-audit", ...wanted], env);
  for (const name of wanted) {
    const problem = await packageProblem(name, destination, voice);
    if (problem) die(`npm left a missing or unusable package in ${destination}: ${problem}. Run check again.`);
  }
  fs.writeFileSync(path.join(destination, ".complete"), wanted.join("\n"), { flag: "wx" });
  return "npm";
}

async function launchBrowser() {
  const launcher = chromium();
  const executablePath = launcher.executablePath();
  try {
    return await launchForThisRun(env => launcher.launch({ executablePath, env }));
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
  const core = createRequire(local("playwright", packageHome("playwright"))).resolve("playwright-core/package.json");
  const metadata = fs.readFileSync(path.join(path.dirname(core), "browsers.json"));
  const { browsers } = JSON.parse(metadata);
  if (!Array.isArray(browsers) || !browsers.some(b => b.name === "chromium")) throw Error("missing browser revisions");
  const marker = path.join(root, path.basename(bundle), "INSTALLATION_COMPLETE");
  return { root, expected, marker, revision: sha(metadata) };
}

function installBrowser(executable) {
  let target;
  try {
    target = browserDestination(executable);
  } catch (error) {
    die(`Cannot establish the Chromium installation destination: ${error.message}`);
  }
  const { root, expected, marker, revision } = target;
  const stale = fs.existsSync(marker) ? `. Setup will first remove the stale installation marker at ${marker}` : "";
  requireApproval("browser", `Chromium unavailable at ${expected}`,
    `Playwright will install Chromium and its supporting binaries (including FFmpeg and the headless shell) under ${root}${stale}`, [revision]);
  if (stale) fs.rmSync(marker);
  install(process.execPath, [path.join(modules("playwright"), "playwright", "cli.js"), "install", "chromium"], {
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
  const entry = local("kokoro-js", packageHome("kokoro-js"));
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
function checkVoiceData() {
  const entry = local("kokoro-js", packageHome("kokoro-js"));
  const problem = voiceProblem(entry, modules("kokoro-js"), voice);
  if (problem) throw Error(problem);
}

async function prepareVoice() {
  try {
    const result = await prepareModel({
      root: effectiveHome(models), id: KOKORO_MODEL, files: modelFiles, voice,
      approve: requireApproval, load: localModel, checkVoice: checkVoiceData, download: root => loadModel(root, true),
    });
    kokoro = result.model;
    return result.step;
  } catch (error) {
    die(`Kokoro model repair failed: ${error.message}`);
  }
}

async function checkSpeechTools(frames) {
  checkSpeech();
  if (frames) {
    await checkVideoTools();
    if (!await checkConversion(true)) die("ffmpeg cannot convert stereo recordings to a 48 kHz mono PCM s16le WAV. Ask before changing ffmpeg.");
  }
  if (!flags["tts-command"] && engineName() === "sapi") return;
  if (!frames) checkBinaries(["ffmpeg"]);
  if (!await checkConversion()) die("ffmpeg cannot convert speech to a 48 kHz mono PCM s16le WAV. Ask before changing ffmpeg.");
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
    await checkSpeechTools(frames);
    if (useKokoro()) {
      if (!/^[a-z]{2}_[a-z0-9_]+$/.test(voice)) die(`invalid Kokoro voice "${voice}"`);
      wanted.push("kokoro-js");
    }
  }
  const checked = await Promise.all(wanted.map(async name => ({ name, problem: await packageProblem(name, packageHome(name), voice) })));
  const missing = checked.filter(p => p.problem);
  if (missing.length) return installPackages(missing.map(p => p.name), missing.map(p => p.problem));
  if (frames && await checkBrowser()) return "Chromium";
  if (speech && useKokoro()) return prepareVoice();
}

export {
  HOME, packageHome, KOKORO_VOICE, die, verb, flags, storyboardArg, sha,
  isWSL, ENGINES, engineName, ttsKey, prepare, launchBrowser, kokoro, checkVoiceData,
};
