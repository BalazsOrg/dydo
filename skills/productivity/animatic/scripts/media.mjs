import { spawnSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { program } from "./programs.mjs";

export const FPS = 30;
export const SR = 48000;

export function discard(dir) {
  try {
    fs.rmSync(dir, { recursive: true, force: true });
  } catch {}
}

const scratches = new Set();
process.once("exit", () => scratches.forEach(discard));

// Keep intermediate files private even when the caller chooses an output
// beside existing files. WSL speech jobs can request a Windows-visible parent.
export async function withScratch(work, parent = os.tmpdir()) {
  const dir = fs.mkdtempSync(path.join(parent, "animatic-"));
  scratches.add(dir);
  try {
    return await work(dir);
  } finally {
    discard(dir);
  }
}

// The folder directly in `temporary` that holds a profile's socket. Chromium makes it and links to it.
function socketFolder(profile, temporary) {
  try {
    const folder = path.dirname(fs.readlinkSync(path.join(profile, "SingletonSocket")));
    return fs.realpathSync.native(path.dirname(folder)) === temporary ? [folder] : [];
  } catch {
    return [];
  }
}

// A failed or stopped run kills Chromium outright, which leaves what it and Playwright made in the temporary
// directory. Playwright makes its folders in one folder of this run. Chromium keeps the caller's environment, as a
// socket's path has a short limit, and the profile there tells which folder it put the socket in.
export async function launchForThisRun(launch) {
  const temporary = fs.realpathSync.native(os.tmpdir());
  const dir = fs.mkdtempSync(path.join(temporary, "animatic-"));
  const sockets = [];
  const note = () => {
    if (!fs.existsSync(dir)) return;
    sockets.push(...fs.readdirSync(dir).flatMap(name => socketFolder(path.join(dir, name), temporary)));
  };
  const remove = () => {
    note();
    [...sockets, dir].forEach(discard);
  };
  // Playwright adds an exit listener as it starts Chromium: it kills Chromium and takes the profile away. The
  // removal registered before it still finds the profile's link. It must run again after it, since Chromium can
  // write on until it is killed.
  process.on("exit", remove);
  const listeners = process.listenerCount("exit");
  const watch = setInterval(() => {
    if (process.listenerCount("exit") === listeners) return;
    clearInterval(watch);
    process.on("exit", remove);
  }, 1);
  const env = { ...process.env };
  const names = process.platform === "win32" ? ["TEMP", "TMP"] : ["TMPDIR"];
  for (const name of names) process.env[name] = dir;
  try {
    const browser = await launch(env);
    note();
    return browser;
  } finally {
    for (const name of names) {
      if (env[name] === undefined) delete process.env[name];
      else process.env[name] = env[name];
    }
    clearInterval(watch);
    // Once it has started, one removal is enough, after Playwright's listener.
    process.off("exit", remove);
    process.off("exit", remove);
    process.on("exit", remove);
  }
}

export function wavArgs(raw, wav) {
  return ["-y", "-v", "error", "-xerror", "-i", raw, "-ar", String(SR), "-ac", "1", "-c:a", "pcm_s16le", wav];
}

// A 48kHz mono 16-bit WAV's samples, or null for anything else.
export const pcm = (file) => {
  const b = fs.readFileSync(file);
  if (b.toString("ascii", 0, 4) !== "RIFF" || b.toString("ascii", 8, 12) !== "WAVE") return null;
  const end = 8 + b.readUInt32LE(4);
  if (end > b.length) return null;
  let fmt;
  for (let off = 12; off + 8 <= end; ) {
    const id = b.toString("ascii", off, off + 4);
    const size = b.readUInt32LE(off + 4);
    const next = off + 8 + size;
    if (next > end) return null;
    if (id === "fmt ") {
      if (size < 16) return null;
      fmt = { tag: b.readUInt16LE(off + 8), ch: b.readUInt16LE(off + 10), rate: b.readUInt32LE(off + 12), bits: b.readUInt16LE(off + 22) };
    }
    if (id === "data") {
      if (!fmt || fmt.tag !== 1 || fmt.ch !== 1 || fmt.rate !== SR || fmt.bits !== 16) return null;
      if (size % 2) return null;
      return b.subarray(off + 8, next);
    }
    off = next + (size % 2);
  }
  return null;
};

// Use a short segment of the bundled PCM for both a Kokoro line and
// a stereo recording. Each sample has an exact duration at both rates.
export async function checkConversion(recording = false) {
  return withScratch(dir => {
    const rate = recording ? 44100 : 24000;
    const channels = recording ? 2 : 1;
    const bytes = 2 * channels;
    const dataSize = rate * bytes / 20;
    const source = fs.readFileSync(new URL("../probe/track.wav", import.meta.url)).subarray(0, 44 + dataSize);
    source.writeUInt32LE(36 + dataSize, 4);
    source.writeUInt16LE(channels, 22);
    source.writeUInt32LE(rate, 24);
    source.writeUInt32LE(rate * bytes, 28);
    source.writeUInt16LE(bytes, 32);
    source.writeUInt32LE(dataSize, 40);
    const raw = path.join(dir, "source.wav");
    const wav = path.join(dir, "converted.wav");
    fs.writeFileSync(raw, source);
    const result = spawnSync(program("ffmpeg"), wavArgs(raw, wav));
    return result.status === 0 && fs.existsSync(wav) && pcm(wav)?.length === 2 * SR / 20;
  });
}

export function encodeArgs(list, track, frames, keys, out) {
  return ["-y", "-hide_banner", "-v", "error", "-f", "concat", "-safe", "0", "-i", list, "-i", track,
    "-map", "0:v", "-map", "1:a", "-vf", `setsar=1,format=yuv420p,fps=${FPS}`, "-frames:v", String(frames),
    "-c:v", "libx264", "-preset", "superfast", "-tune", "stillimage", "-crf", "26", "-g", String(10 * FPS), "-force_key_frames", keys,
    "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "128k", "-ac", "1", "-t", (frames / FPS).toFixed(6),
    "-movflags", "+faststart", out];
}

export function comparisonArgs(out, refs, pick) {
  return ["-v", "error", "-i", out, "-f", "concat", "-safe", "0", "-i", refs, "-filter_complex",
    `[0:v]select=${pick},format=yuv420p,settb=1/${FPS},setpts=N[a];[1:v]setsar=1,format=yuv420p,settb=1/${FPS},setpts=N[b];[a][b]ssim=stats_file=-`,
    "-f", "null", "-"];
}

export function volumeArgs(out) {
  return ["-i", out, "-map", "0:a", "-af", "volumedetect", "-f", "null", "-"];
}

function hasStreams(input) {
  const probe = spawnSync(program("ffprobe"), [
    "-v", "error", "-show_entries", "stream=codec_type,codec_name", "-of", "json", input,
  ], { encoding: "utf8" });
  if (probe.status !== 0) return false;
  try {
    const { streams } = JSON.parse(probe.stdout);
    return streams.some(s => s.codec_type === "video" && s.codec_name === "h264")
      && streams.some(s => s.codec_type === "audio" && s.codec_name === "aac");
  } catch {
    return false;
  }
}

function canVerify(args, expected) {
  const result = spawnSync(program("ffmpeg"), ["-hide_banner", "-nostats", ...args], { encoding: "utf8" });
  return result.status === 0 && expected.test(result.stdout + result.stderr);
}

// Exercise the same seekable file and faststart rewrite as stitch. Only the
// three-frame movie is temporary. Never write into the project or toolchain.
export function checkMedia() {
  const list = fileURLToPath(new URL("../probe/frames.ffconcat", import.meta.url));
  const wav = fileURLToPath(new URL("../probe/track.wav", import.meta.url));
  return withScratch(dir => {
    const movie = path.join(dir, "sample.mp4");
    const encoded = spawnSync(program("ffmpeg"), encodeArgs(list, wav, 3, "0.0000", movie));
    if (encoded.status !== 0 || !hasStreams(movie)) {
      return "Cannot verify PNG concat, WAV, libx264 and AAC in a faststart MP4";
    }
    if (!canVerify(comparisonArgs(movie, list, "eq(n\\,0)"), /All:/)) {
      return "Cannot verify the rendered frames with SSIM";
    }
    if (!canVerify(volumeArgs(movie), /mean_volume:/)) {
      return "Cannot measure the audio with volumedetect";
    }
  });
}
