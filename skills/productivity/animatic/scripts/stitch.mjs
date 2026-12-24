import { execFileSync, spawn, spawnSync } from "node:child_process";
import fs from "node:fs";
import { FPS, SR, pcm, withScratch, encodeArgs, comparisonArgs, volumeArgs } from "./media.mjs";
import path from "node:path";
import { outputs } from "./outputs.mjs";
import { program } from "./programs.mjs";
import { die, flags, ttsKey } from "./toolchain.mjs";
import { voiceFile, toWav, saveRate, wordCount } from "./speech.mjs";

const wavHeader = (bytes) => {
  const h = Buffer.alloc(44);
  h.write("RIFF", 0);
  h.writeUInt32LE(36 + bytes, 4);
  h.write("WAVE", 8);
  h.write("fmt ", 12);
  h.writeUInt32LE(16, 16);
  h.writeUInt16LE(1, 20);
  h.writeUInt16LE(1, 22);
  h.writeUInt32LE(SR, 24);
  h.writeUInt32LE(SR * 2, 28);
  h.writeUInt16LE(2, 32);
  h.writeUInt16LE(16, 34);
  h.write("data", 36);
  h.writeUInt32LE(bytes, 40);
  return h;
};

async function samplesFor(m, build, key) {
  if (!fs.existsSync(m.png)) die(`entry ${m.n}: no frame at ${m.png}. Run render first.`);
  if (m.say !== undefined && !m.audio) {
    m.audio = voiceFile(build, m, key);
    m.generated = true;
  }
  if (m.audio && !fs.existsSync(m.audio)) die(`entry ${m.n}: no speech yet. Run speak first.`);
  let samples = Buffer.alloc(0);
  if (m.audio) {
    samples = pcm(m.audio);
    if (m.generated && !samples?.length) die(`entry ${m.n}: incomplete speech take. Run speak again.`);
    if (!samples) {
      samples = await withScratch(async dir => {
        const converted = path.join(dir, "recording.wav");
        await toWav(m.audio, converted);
        return pcm(converted);
      });
    }
    if (!samples?.length) die(`entry ${m.n}: empty or invalid audio recording`);
  }
  return samples;
}

// One still per moment, held for its line, at a constant 30fps: every player
// and site plays it (a variable-rate file of one frame per moment shows
// nothing in Windows' player and is mangled on upload). Each moment lasts a
// whole number of frames, so the audio, the timeline and the video agree to
// the sample. x264 is fast here: a held still is all skipped blocks.
const frameCount = seconds => Math.max(2, Math.round(seconds * FPS));
const playbackSeconds = seconds => frameCount(seconds) / FPS;
const stitch = async ({ movie: out, build, moments }) => {
  const gap = Number(flags.gap ?? 0.3);
  const movie = outputs.stage(out);
  const key = ttsKey();
  const chunks = [];
  const timeline = [];
  let frames = 0;
  let spokenWords = 0;
  let spokenSamples = 0;
  const images = new Map();
  for (const m of moments) {
    images.set(m.finalPng ?? m.png, m.png);
    const samples = await samplesFor(m, build, key);
    const speech = samples.length / 2 / SR;
    // The full take measures the voice even when playback trims or holds it.
    if (m.generated && m.say && samples.length) {
      spokenSamples += samples.length / 2;
      spokenWords += wordCount(m.say);
    }
    let sum = 0;
    for (let k = 0; k + 1 < samples.length; k += 2) sum += samples.readInt16LE(k) ** 2;
    const db = samples.length ? 10 * Math.log10(sum / (samples.length / 2) / 32768 ** 2 + 1e-12) : null;
    const count = frameCount(m.seconds ?? speech + gap);
    const buf = Buffer.alloc(((count * SR) / FPS) * 2);
    samples.copy(buf, 0, 0, Math.min(samples.length, buf.length));
    chunks.push(buf);
    timeline.push({ n: m.n, cut: m.cut, start: Number((frames / FPS).toFixed(3)), seconds: Number((count / FPS).toFixed(3)), frames: [frames, frames + count], say: m.say ?? null, frame: m.finalPng ?? m.png, db: db === null ? null : Number(db.toFixed(1)) });
    frames += count;
  }
  const t = frames / FPS;
  const audio = Buffer.concat(chunks);
  const r = await withScratch(scratch => {
    const track = path.join(scratch, "track.wav");
    fs.writeFileSync(track, Buffer.concat([wavHeader(audio.length), audio]));
    const list = path.join(scratch, "frames.ffconcat");
    const q = (p) => `'${p.replace(/'/g, "'\\''")}'`;
    // Each still read at 30fps, so its timestamps land on whole frames (a PNG's
    // default 1/25 time base would shift a Cut by a frame). The last frame
    // again after the end, so the last moment runs its full length before
    // -frames:v stops the video.
    const entry = (frame, n) => `file ${q(images.get(frame))}\noption framerate ${FPS}\nduration ${(n / FPS).toFixed(6)}\n`;
    fs.writeFileSync(list, `ffconcat version 1.0\n${timeline.map((s) => entry(s.frame, s.frames[1] - s.frames[0])).join("")}${entry(timeline.at(-1).frame, 1)}`);
    // Straight from the PNGs: each still converted to yuv420p once, then
    // repeated to 30fps; a keyframe at every moment, so a seek lands clean.
    const keys = timeline.map((s) => Math.max(0, s.frames[0] / FPS - 0.001).toFixed(4)).join(",");
    return spawnSync(program("ffmpeg"), encodeArgs(list, track, frames, keys, movie), { encoding: "utf8" });
  }, path.dirname(out));
  if (r.status !== 0) die(`ffmpeg failed: ${r.stderr}`);
  fs.writeFileSync(outputs.stage(path.join(build, "timeline.json")), JSON.stringify(timeline, null, 2));
  if (spokenSamples > 20 * SR && spokenWords > 0) {
    outputs.afterPublish(() => saveRate(key, spokenWords * SR / spokenSamples));
  }
  return { out, movie, timeline, images, total: t, frames };
};

// ---------------------------------------------------------------- verify

const ff = (args) =>
  new Promise((resolve, reject) => {
    const p = spawn(program("ffmpeg"), ["-hide_banner", "-nostats", ...args], { stdio: ["ignore", "pipe", "pipe"] });
    let text = "";
    p.stdout.on("data", (d) => (text += d));
    p.stderr.on("data", (d) => (text += d));
    p.on("error", reject);
    p.on("close", code => code === 0 ? resolve(text) : reject(Error("ffmpeg verification failed: " + text)));
  });

// The checks a person would make on the MP4, made here on every moment: the
// streams, rate and length; each moment's first, middle and last video frame
// matching its PNG, so it is on screen from its start to its end; and the
// voice audible.
const verify = async ({ movie: out, timeline, images, total, frames }) => {
  const problems = [];
  const info = JSON.parse(execFileSync(program("ffprobe"), ["-v", "error", "-show_entries", "format=duration:stream=codec_type,avg_frame_rate,nb_frames,pix_fmt", "-of", "json", out]).toString());
  const types = info.streams.map((s) => s.codec_type).sort().join(",");
  const video = info.streams.find((s) => s.codec_type === "video") ?? {};
  const len = Number(info.format.duration);
  if (types !== "audio,video") problems.push(`streams are ${types}, not one video and one audio`);
  if (video.avg_frame_rate !== `${FPS}/1`) problems.push(`the video runs at ${video.avg_frame_rate} fps, not a constant ${FPS}`);
  if (video.pix_fmt !== "yuv420p") problems.push(`the video is ${video.pix_fmt}, not yuv420p`);
  if (Number(video.nb_frames) !== frames) problems.push(`the video has ${video.nb_frames} frames, not ${frames}`);
  if (Math.abs(len - total) > 0.2) problems.push(`runs ${len.toFixed(1)}s against a timeline of ${total.toFixed(1)}s`);
  // One pass: pick the sampled frames out of the video and line each up with
  // its PNG. Two different dark frames still score 0.92-0.98, so a match is
  // 0.99 up.
  const samples = [];
  for (const s of timeline) {
    const [a, b] = s.frames;
    const at = { first: a, middle: Math.floor((a + b) / 2), last: b - 1 };
    const seen = new Set();
    for (const [where, n] of Object.entries(at)) if (!seen.has(n)) seen.add(n) && samples.push({ s, n, where });
  }
  const [ssimLog, vol] = await withScratch(async dir => {
    const refs = path.join(dir, "refs.ffconcat");
    const q = (p) => `'${p.replace(/'/g, "'\\''")}'`;
    fs.writeFileSync(refs, `ffconcat version 1.0\n${samples.map((x) => `file ${q(images.get(x.s.frame))}\nduration 1\n`).join("")}`);
    const pick = samples.map((x) => `eq(n\\,${x.n})`).join("+");
    const checks = await Promise.allSettled([
      ff(comparisonArgs(out, refs, pick)),
      ff(volumeArgs(out)),
    ]);
    for (const check of checks) if (check.status === "rejected") throw check.reason;
    return checks.map(check => check.value);
  });
  const ssims = [...ssimLog.matchAll(/All:([\d.]+)/g)].map((m) => Number(m[1]));
  const bad = new Set();
  samples.forEach((x, i) => {
    if (ssims[i] >= 0.99 || bad.has(x.s.n)) return;
    bad.add(x.s.n);
    problems.push(`moment ${x.s.n}: its ${x.where} frame (${(x.n / FPS).toFixed(2)}s) does not match its PNG (SSIM ${ssims[i]?.toFixed(3) ?? "none"})`);
  });
  for (const s of timeline) if (s.say && !(s.db > -40)) problems.push(`moment ${s.n}: its line is silent (${s.db} dB)`);
  const mean = Number((vol.match(/mean_volume: (-?[\d.]+)/) ?? [])[1] ?? -91);
  if (mean < -40) problems.push(`the voice is not audible (mean ${mean} dB)`);
  const summary = `1 video + 1 audio stream, ${len.toFixed(1)}s at ${video.avg_frame_rate} fps; ${timeline.length - bad.size} of ${timeline.length} moments on screen start to end and matching their PNGs (${samples.length} frames sampled, SSIM >= ${Math.min(...ssims).toFixed(3)}); voice at ${mean} dB mean`;
  return { problems, summary };
};

export { playbackSeconds, stitch, verify };
