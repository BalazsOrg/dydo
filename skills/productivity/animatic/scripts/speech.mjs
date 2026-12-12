import { execFileSync, spawn } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { die, flags, HOME, SR, sha, isWSL, ENGINES, engineName, ttsKey, KOKORO_VOICE, kokoro } from "./toolchain.mjs";

// Speech is cached by line + voice (or command), so a revision re-voices only
// the lines it changed.
const voiceFile = (build, m, key) => path.join(build, "voice", sha(`${key}\n${m.say}`) + ".wav");

const run = (cmd, args, { input, shell = false, inherit = false } = {}) =>
  new Promise((resolve, reject) => {
    const p = spawn(cmd, args, { shell, stdio: ["pipe", "ignore", inherit ? "inherit" : "pipe"] });
    let err = "";
    p.stderr?.on("data", (d) => (err += d));
    p.stdin.end(input ?? "");
    p.on("error", reject);
    p.on("close", (code) => (code === 0 ? resolve() : reject(new Error(`${cmd} exited ${code}: ${err.slice(0, 400)}`))));
  });

const pool = async (items, size, fn) => {
  const queue = [...items];
  await Promise.all(Array.from({ length: Math.min(size, queue.length) }, async () => {
    while (queue.length) await fn(queue.shift());
  }));
};

const toWav = (raw, wav) => run("ffmpeg", ["-y", "-v", "error", "-i", raw, "-ar", String(SR), "-ac", "1", "-c:a", "pcm_s16le", wav]);

// Windows' voice: every line in one PowerShell, straight to 48kHz mono WAV.
// Starting PowerShell costs more than speaking a line, so it starts once.
const speakSapi = async (jobs) => {
  const win = (p) => (isWSL() ? execFileSync("wslpath", ["-w", p]).toString().trim() : p);
  const list = path.join(path.dirname(jobs[0].wav), `.sapi-${process.pid}.json`);
  fs.writeFileSync(list, JSON.stringify(jobs.map((j) => ({ text: j.text, out: win(j.wav) }))));
  const q = (s) => `'${s.replace(/'/g, "''")}'`;
  const script = [
    "Add-Type -AssemblyName System.Speech",
    "$s = New-Object System.Speech.Synthesis.SpeechSynthesizer",
    flags.voice ? `$s.SelectVoice(${q(String(flags.voice))})` : "",
    `$f = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(${SR}, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)`,
    `foreach ($j in ([IO.File]::ReadAllText(${q(win(list))}, [Text.Encoding]::UTF8) | ConvertFrom-Json)) { $s.SetOutputToWaveFile($j.out, $f); $s.Speak($j.text) }`,
    "$s.Dispose()",
  ].filter(Boolean).join("; ");
  try {
    await run(process.platform === "win32" ? "powershell" : "powershell.exe", ["-NoProfile", "-NonInteractive", "-Command", script]);
  } finally {
    fs.rmSync(list, { force: true });
  }
};

// One line through say or espeak: text in a file, audio out, then WAV.
const speakOne = async (engine, text, wav) => {
  const voice = flags.voice === undefined ? [] : ["-v", String(flags.voice)];
  const base = wav.replace(/\.wav$/, ".src");
  const txt = `${base}.txt`;
  fs.writeFileSync(txt, text);
  const raw = engine === "say" ? `${base}.aiff` : `${base}.wav`;
  try {
    if (engine === "say") await run("say", [...voice, "-o", raw, "-f", txt]);
    else await run(engine, [...voice, "-w", raw, "-f", txt]);
    await toWav(raw, wav);
  } finally {
    fs.rmSync(txt, { force: true });
    fs.rmSync(raw, { force: true });
  }
};

// Any engine: the line arrives on stdin and as {text}. {out} is a path with
// no extension: the command writes {out}.wav, {out}.mp3, whatever its tool
// produces, and it is converted to WAV here.
const speakCommand = async (command, text, wav) => {
  const base = wav.replace(/\.wav$/, ".src");
  const quoted = (s) => `'${s.replace(/'/g, `'\\''`)}'`;
  const cmd = command.replaceAll("{out}", quoted(base)).replaceAll("{text}", quoted(text));
  const written = () => fs.readdirSync(path.dirname(base)).filter((f) => f.startsWith(path.basename(base))).map((f) => path.join(path.dirname(base), f));
  let failed;
  try {
    await run(cmd, [], { shell: true, input: text, inherit: true });
  } catch (e) {
    failed = e;
  }
  const raw = written().find((f) => fs.statSync(f).size > 0);
  try {
    if (!raw) throw new Error(failed ? failed.message : `the command wrote nothing (or an empty file) at ${base}.*`);
    await toWav(raw, wav);
  } finally {
    for (const f of written()) fs.rmSync(f, { force: true });
  }
};

const speakKokoro = async (text, wav) => {
  const audio = await kokoro.generate(text, { voice: String(flags.voice ?? KOKORO_VOICE) });
  const tmp = wav.replace(/\.wav$/, ".src.wav");
  try {
    await audio.save(tmp);
    await toWav(tmp, wav);
  } finally {
    fs.rmSync(tmp, { force: true });
  }
};

// A WAV with speech in it. An empty or broken one is a failed line, never a
// cached one.
const voiced = (wav) => {
  try {
    const p = pcm(wav);
    return p ? p.length > 0 : duration(wav) > 0;
  } catch {
    return false;
  }
};

async function synthBatch(todo, errors) {
  const command = flags["tts-command"];
  const engine = command ? null : engineName();
  const attempt = async (j) => {
    try {
      if (command) await speakCommand(command, j.text, j.wav);
      else if (engine === "kokoro") await speakKokoro(j.text, j.wav);
      else await speakOne(engine, j.text, j.wav);
    } catch (e) {
      errors.set(j, e.message);
    }
  };
  if (!command && engine === "sapi") {
    try {
      await speakSapi(todo);
    } catch (e) {
      for (const j of todo) errors.set(j, e.message);
    }
  } else {
    await pool(todo, engine === "kokoro" ? 1 : 4, attempt);
  }
}

const RETRIES = 3;

// Lines -> WAVs, through whichever voice is in force: built-in voices in
// parallel (SAPI in one batch), Kokoro in turn. Online voices drop lines now
// and then (edge-tts: "No audio received"), so a line that fails or comes back
// empty is retried, with a short backoff, before the run stops.
const synthAll = async (jobs) => {
  if (!jobs.length) return;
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
    todo = todo.filter((j) => !voiced(j.wav));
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
      name = execFileSync(process.platform === "win32" ? "powershell" : "powershell.exe", ["-NoProfile", "-NonInteractive", "-Command",
        "Add-Type -AssemblyName System.Speech; (New-Object System.Speech.Synthesis.SpeechSynthesizer).Voice.Name"]).toString().trim();
    } catch {}
  }
  if (!name && engine === "kokoro") name = KOKORO_VOICE;
  return `${ENGINES[engine]}, ${name ? `voice "${name}"` : "its default voice"}`;
};

// Speaking rate per voice, in words per second, so `estimate` predicts the
// voice actually in use. setup measures it once; every stitch refines it.
const RATES = path.join(HOME, "rates.json");
const DEFAULT_RATE = 2.3;
const readRates = () => {
  try {
    const entries = Object.entries(JSON.parse(fs.readFileSync(RATES, "utf8")));
    return Object.fromEntries(entries.filter(([, rate]) => Number.isFinite(rate) && rate > 0));
  } catch {
    return {};
  }
};
const saveRate = (key, rate) => {
  fs.mkdirSync(HOME, { recursive: true });
  fs.writeFileSync(RATES, JSON.stringify({ ...readRates(), [key]: Number(rate.toFixed(3)) }, null, 2));
};
const wordCount = (s) => (s ?? "").split(/\s+/).filter(Boolean).length;

// Short sentences, a number and a spelled-out identifier: the shape of real
// narration, pauses included, so the rate it gives holds for real lines.
const SAMPLE =
  "Here's the problem: the limiter counted requests per IP address, not per customer. Behind the load balancer every customer shared one address, so one busy client could block everyone else. The fix is in rate limit dot ts, where line four now keys on the API key instead. Two lines added, one removed, and the test called counts each key separately now passes.";

const calibrate = async () => {
  const wav = path.join(os.tmpdir(), `animatic-calibrate-${process.pid}.wav`);
  await synthAll([{ text: SAMPLE, wav, where: "calibration" }]);
  const rate = wordCount(SAMPLE) / duration(wav);
  fs.rmSync(wav);
  saveRate(ttsKey(), rate);
  return rate;
};

const speak = async ({ build, moments }) => {
  const key = ttsKey();
  const jobs = [];
  for (const m of moments) {
    if (m.say === undefined || m.audio) continue;
    m.audio = voiceFile(build, m, key);
    if (!voiced(m.audio)) jobs.push({ text: m.say, wav: m.audio, where: `entry ${m.n}` });
  }
  await synthAll(jobs);
  console.log(`voiced ${jobs.length} line${jobs.length === 1 ? "" : "s"} (${moments.filter((m) => m.say !== undefined).length - jobs.length} cached)`);
};

// A 48kHz mono 16-bit WAV's samples, or null for anything else.
const pcm = (file) => {
  const b = fs.readFileSync(file);
  if (b.toString("ascii", 0, 4) !== "RIFF" || b.toString("ascii", 8, 12) !== "WAVE") return null;
  let fmt;
  for (let off = 12; off + 8 <= b.length; ) {
    const id = b.toString("ascii", off, off + 4);
    const size = b.readUInt32LE(off + 4);
    if (id === "fmt ") fmt = { tag: b.readUInt16LE(off + 8), ch: b.readUInt16LE(off + 10), rate: b.readUInt32LE(off + 12), bits: b.readUInt16LE(off + 22) };
    if (id === "data") {
      if (!fmt || fmt.tag !== 1 || fmt.ch !== 1 || fmt.rate !== SR || fmt.bits !== 16) return null;
      return b.subarray(off + 8, Math.min(b.length, off + 8 + size));
    }
    off += 8 + size + (size % 2);
  }
  return null;
};

const duration = (file) => {
  const p = pcm(file);
  if (p) return p.length / 2 / SR;
  return Number(execFileSync("ffprobe", ["-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", file]).toString().trim());
};


export {
  voiceFile, pool, toWav, synthAll, voiceLabel, readRates, saveRate, DEFAULT_RATE,
  wordCount, calibrate, speak, pcm, duration,
};
