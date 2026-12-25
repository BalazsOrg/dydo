import { execFileSync, spawn } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { pcm, SR, wavArgs, withScratch } from "./media.mjs";
import { checkPathArgument, fillCommand, program, shellOptions } from "./programs.mjs";
import { die, verb, flags, HOME, sha, isWSL, ENGINES, engineName, ttsKey, KOKORO_VOICE, kokoro, checkVoiceData } from "./toolchain.mjs";

// Older writers could cache a playable fragment after a failed command.
// Leave those files intact and share only takes from the checked writer.
const numbered = (base, n, extension) => base + (n > 1 ? "-" + n : "") + extension;

const voiceFile = (build, m, key) => {
  const dir = path.join(build, "voice");
  const base = sha(`pcm-v2\n${key}\n${m.say}`);
  const names = fs.existsSync(dir) ? fs.readdirSync(dir).sort() : [];
  const take = names.find(name => name.startsWith(base) && /^(-\d+)?\.wav$/.test(name.slice(base.length)) && voiced(path.join(dir, name)));
  if (take) return path.join(dir, take);
  for (let n = 1; ; n++) {
    const file = path.join(dir, numbered(base, n, ".wav"));
    if (!fs.lstatSync(file, { throwIfNoEntry: false })) return file;
  }
};

// A voice command writes its stderr to a file, not a pipe: a program it leaves running can go on writing there, and
// the line does not wait for that program. What comes into these files is shown as it comes.
const logs = new Map();
const written = (file, from, most = Infinity) => {
  if (!fs.existsSync(file)) return Buffer.alloc(0);
  const log = fs.openSync(file);
  try {
    const { size } = fs.fstatSync(log);
    const start = Math.max(from, size - most);
    const part = Buffer.alloc(Math.max(0, size - start));
    return part.subarray(0, fs.readSync(log, part, 0, part.length, start));
  } finally {
    fs.closeSync(log);
  }
};
const show = () => {
  for (const [file, shown] of logs) {
    const more = written(file, shown);
    if (!more.length) continue;
    process.stderr.write(more);
    logs.set(file, shown + more.length);
  }
};
const follow = file => {
  if (!logs.size) {
    setInterval(show, 100).unref();
    // Before the exit listeners that remove the takes' folders, where these files are.
    process.prependOnceListener("exit", show);
  }
  if (!logs.has(file)) logs.set(file, 0);
  return fs.openSync(file, "a");
};

// With `log`, a shell command whose stderr goes to that file. `name` is what an error calls the program.
const run = (cmd, args, { input, shell = false, log, name = cmd } = {}) =>
  new Promise((resolve, reject) => {
    const to = log ? follow(log) : "pipe";
    const from = log ? fs.fstatSync(to).size : 0;
    const p = spawn(shell ? cmd : program(cmd), args, { ...(shell && shellOptions()), stdio: ["pipe", "ignore", to] });
    if (log) fs.closeSync(to);
    let err = "";
    p.stderr?.on("data", (d) => (err += d));
    // A program may end before it reads its input. How it ended says whether it failed.
    p.stdin.on("error", () => {});
    p.stdin.end(input ?? "");
    p.on("error", reject);
    p.on("close", (code) => {
      show();
      if (code === 0) return resolve();
      // A shell pipeline's own error comes last.
      reject(new Error(`${name} exited ${code}: ${log ? written(log, from, 2000).toString().trim().slice(-400) : err.slice(0, 400)}`));
    });
  });

const pool = async (items, size, fn) => {
  const queue = [...items];
  await Promise.all(Array.from({ length: Math.min(size, queue.length) }, async () => {
    while (queue.length) await fn(queue.shift());
  }));
};

const toWav = (raw, wav) => run("ffmpeg", wavArgs(raw, wav));

// Windows' voice: every line in one PowerShell, straight to 48kHz mono WAV.
// Starting PowerShell costs more than speaking a line, so it starts once.
const speakSapi = async (jobs, dir) => {
  const win = (p) => (isWSL() ? execFileSync("wslpath", ["-w", p]).toString().trim() : p);
  const list = path.join(dir, "jobs.json");
  fs.writeFileSync(list, JSON.stringify(jobs.map((j) => ({ text: j.text, out: win(j.wav) }))));
  const q = (s) => `'${s.replace(/'/g, "''")}'`;
  const script = [
    "$ErrorActionPreference = 'Stop'",
    "Add-Type -AssemblyName System.Speech",
    "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer",
    flags.voice ? `$s.SelectVoice(${q(String(flags.voice))})` : "",
    `$f = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(${SR}, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)`,
    `try { foreach ($j in ([IO.File]::ReadAllText(${q(win(list))}, [Text.Encoding]::UTF8) | ConvertFrom-Json)) { $s.SetOutputToWaveFile($j.out, $f); $s.Speak($j.text) } } finally { $s.Dispose() }`,
  ].filter(Boolean).join("; ");
  await run(process.platform === "win32" ? "powershell" : "powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", script]);
};

// One line through say or espeak: text in a file, audio out, then WAV.
const speakOne = async (engine, text, wav, base) => {
  const voice = flags.voice === undefined ? [] : ["-v", String(flags.voice)];
  const txt = `${base}.txt`;
  fs.writeFileSync(txt, text);
  const raw = engine === "say" ? `${base}.aiff` : `${base}.wav`;
  if (engine === "say") await run("say", [...voice, "-o", raw, "-f", txt]);
  else await run(engine, [...voice, "-w", raw, "-f", txt]);
  await toWav(raw, wav);
};

// Any engine: the line arrives on stdin and as {text}. {out} is a path with
// no extension: the command writes {out}.wav, {out}.mp3, whatever its tool
// produces, and it is converted to WAV here.
const speakCommand = async (command, text, wav, base) => {
  const cmd = fillCommand(command, { out: base, text });
  const takes = () => fs.readdirSync(path.dirname(base)).filter((f) => f.startsWith(path.basename(base))).map((f) => path.join(path.dirname(base), f));
  // Beside the take, not beside {out}: that folder goes with the attempt, and a helper may write on.
  await run(cmd, [], { shell: true, input: text, log: wav + ".log", name: command });
  const raw = takes().find((f) => fs.statSync(f).size > 0);
  if (!raw) throw new Error(`the command wrote nothing (or an empty file) at ${base}.*`);
  await toWav(raw, wav);
};

const speakKokoro = async (text, wav, base) => {
  checkVoiceData();
  const audio = await kokoro.generate(text, { voice: String(flags.voice ?? KOKORO_VOICE) });
  const tmp = base + ".wav";
  await audio.save(tmp);
  await toWav(tmp, wav);
};

// Generated takes must be complete PCM. A partial file can still have a duration.
const voiced = (wav) => {
  try {
    return pcm(wav)?.length > 0;
  } catch {
    return false;
  }
};

async function synthBatch(todo, errors) {
  const finish = j => {
    if (!voiced(j.wav)) return;
    try {
      j.keep?.();
    } catch (error) {
      j.unsaved = error;
    }
  };
  const command = flags["tts-command"];
  const engine = command ? null : engineName();
  const attempt = async (j) => {
    try {
      await withScratch(async dir => {
        const base = path.join(dir, "source");
        if (command) await speakCommand(command, j.text, j.wav, base);
        else if (engine === "kokoro") await speakKokoro(j.text, j.wav, base);
        else await speakOne(engine, j.text, j.wav, base);
      }, path.dirname(j.wav));
      finish(j);
    } catch (e) {
      errors.set(j, e.message);
    }
  };
  if (!command && engine === "sapi") {
    try {
      await withScratch(dir => speakSapi(todo, dir), path.dirname(todo[0].wav));
      todo.forEach(finish);
    } catch (e) {
      for (const j of todo) errors.set(j, e.message);
    }
  } else {
    await pool(todo, engine === "kokoro" ? 1 : 4, attempt);
  }
}

const RETRIES = 3;

// The voices that get the takes' folder as an argument. The project chooses that path, so it is looked at once,
// before any of them runs.
const checkTakesFolder = dir => {
  const command = flags["tts-command"];
  if (command ? !command.includes("{out}") : !engineName().startsWith("espeak")) return;
  try {
    checkPathArgument(dir, verb === "say" ? "Write the sample elsewhere with -o <file>" : "Put this animatic elsewhere with --to <folder>");
  } catch (error) {
    die(error.message);
  }
};

// Lines -> WAVs, through whichever voice is in force: built-in voices in
// parallel (SAPI in one batch), Kokoro in turn. Online voices drop lines now
// and then (edge-tts: "No audio received"), so a line that fails or comes back
// empty is retried, with a short backoff, before the run stops.
const synthAll = async (jobs) => {
  if (!jobs.length) return;
  checkTakesFolder(path.dirname(jobs[0].wav));
  const errors = new Map();
  let todo = jobs;
  for (let n = 0; n <= RETRIES && todo.length; n++) {
    if (n) {
      console.warn(`voice: ${todo.length} line${todo.length === 1 ? "" : "s"} failed or came back empty; retry ${n} of ${RETRIES}`);
      await new Promise((r) => setTimeout(r, 1000 * 2 ** (n - 1)));
    }
    for (const j of todo) {
      errors.delete(j);
      fs.rmSync(j.wav, { force: true });
    }
    await synthBatch(todo, errors);
    todo = todo.filter((j) => errors.has(j) || !voiced(j.wav));
  }
  for (const j of todo) fs.rmSync(j.wav, { force: true });
  if (todo.length) {
    const j = todo[0];
    die(`${j.where}: the voice failed ${RETRIES + 1} times on "${j.text.slice(0, 80)}"${errors.get(j) ? `: ${errors.get(j)}` : ", writing no audio"}${todo.length > 1 ? ` (and ${todo.length - 1} more line${todo.length > 2 ? "s" : ""})` : ""}`);
  }
};

// The voice by name, as the user would recognise it.
const voiceLabel = () => {
  if (flags["tts-command"]) return `your command (${flags["tts-command"]})`;
  const engine = engineName();
  let name = flags.voice === undefined ? undefined : String(flags.voice);
  if (!name && engine === "sapi") {
    try {
      name = execFileSync(program(process.platform === "win32" ? "powershell" : "powershell.exe"), ["-NoProfile", "-NonInteractive", "-Command",
        "Add-Type -AssemblyName System.Speech; (New-Object System.Speech.Synthesis.SpeechSynthesizer).Voice.Name"]).toString().trim();
    } catch {}
  }
  if (!name && engine === "kokoro") name = KOKORO_VOICE;
  return `${ENGINES[engine]}, ${name ? `voice "${name}"` : "its default voice"}`;
};

// Speaking rate per voice, in words per second, so `estimate` predicts the
// voice actually in use. stitch learns it from longer narrations.
const LEGACY_RATES = path.join(HOME, "rates.json");
const DEFAULT_RATE = 2.3;
const rateFiles = key => [1, 2, 3, 4, 5, 6, 7, 8].map(n => path.join(HOME, "rates", numbered(sha(key), n, ".json")));
const readRate = (file, key) => {
  try {
    const rate = JSON.parse(fs.readFileSync(file, "utf8"))[key];
    if (Number.isFinite(rate) && rate > 0) return rate;
  } catch {}
};
const measuredRate = key => {
  const rates = rateFiles(key).map(file => readRate(file, key)).filter(Boolean);
  if (!rates.length) return readRate(LEGACY_RATES, "pcm:" + key);
  return rates.reduce((sum, rate) => sum + rate, 0) / rates.length;
};

const addFile = (source, file) => {
  try {
    fs.linkSync(source, file);
  } catch (error) {
    if (error.code === "EEXIST") throw error;
    fs.copyFileSync(source, file, fs.constants.COPYFILE_EXCL);
  }
};

const addRate = (source, files) => {
  for (const file of files) {
    try {
      return addFile(source, file);
    } catch (error) {
      if (error.code !== "EEXIST") throw error;
    }
  }
};

const storeRate = (key, text) => {
  const dir = path.join(HOME, "rates");
  fs.mkdirSync(dir, { recursive: true });
  const scratch = fs.mkdtempSync(path.join(dir, ".saving-"));
  try {
    const temp = path.join(scratch, "rate.json");
    fs.writeFileSync(temp, text);
    addRate(temp, rateFiles(key));
  } finally {
    fs.rmSync(scratch, { recursive: true, force: true });
  }
};
const saveRate = (key, rate) => {
  try {
    storeRate(key, JSON.stringify({ [key]: Number(rate.toFixed(3)) }));
  } catch (error) {
    console.warn(`speaking rate not saved cleanly: ${error.message}`);
  }
};
const wordCount = (s) => (s ?? "").split(/\s+/).filter(Boolean).length;

const keepTake = (build, m, key, wav) => {
  for (;;) {
    const file = voiceFile(build, m, key);
    if (voiced(file)) return;
    try {
      return addFile(wav, file);
    } catch (error) {
      if (error.code !== "EEXIST") throw error;
    }
  }
};

const speak = async ({ build, moments, scratch }) => {
  const key = ttsKey();
  const takes = new Map();
  for (const m of moments) {
    if (m.say === undefined || m.audio) continue;
    const file = voiceFile(build, m, key);
    if (!takes.has(file)) {
      const wav = voiced(file) ? file : path.join(scratch, path.basename(file));
      takes.set(file, { text: m.say, wav, cached: wav === file, where: `entry ${m.n}`, keep: () => keepTake(build, m, key, wav) });
    }
    m.audio = takes.get(file).wav;
    m.generated = true;
  }
  const jobs = [...takes.values()].filter(j => !j.cached);
  await synthAll(jobs);
  const lost = jobs.find(j => j.unsaved);
  if (lost) die(`${lost.where}: cannot save its narration: ${lost.unsaved.message}`);
  console.log(`voiced ${jobs.length} line${jobs.length === 1 ? "" : "s"} (${takes.size - jobs.length} cached)`);
};

const duration = (file) => {
  const p = pcm(file);
  if (p) return p.length / 2 / SR;
  return Number(execFileSync(program("ffprobe"), ["-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", file]).toString().trim());
};


export {
  voiceFile, pool, toWav, synthAll, voiceLabel, measuredRate, saveRate, DEFAULT_RATE,
  wordCount, speak, duration,
};
