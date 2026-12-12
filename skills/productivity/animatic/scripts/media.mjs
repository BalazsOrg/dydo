import { spawnSync } from "node:child_process";
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { fileURLToPath } from "node:url";

export const FPS = 30;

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
  const probe = spawnSync("ffprobe", [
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
  const result = spawnSync("ffmpeg", ["-hide_banner", "-nostats", ...args], { encoding: "utf8" });
  return result.status === 0 && expected.test(result.stdout + result.stderr);
}

// Exercise the same seekable file and faststart rewrite as stitch. Only the
// three-frame movie is temporary. Never write into the project or toolchain.
export function checkMedia() {
  const list = fileURLToPath(new URL("../probe/frames.ffconcat", import.meta.url));
  const wav = fileURLToPath(new URL("../probe/track.wav", import.meta.url));
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), "animatic-media-"));
  const movie = path.join(dir, "sample.mp4");
  try {
    const encoded = spawnSync("ffmpeg", encodeArgs(list, wav, 3, "0.0000", movie));
    if (encoded.status !== 0 || !hasStreams(movie)) {
      return "Cannot verify PNG concat, WAV, libx264 and AAC in a faststart MP4";
    }
    if (!canVerify(comparisonArgs(movie, list, "eq(n\\,0)"), /All:/)) {
      return "Cannot verify the rendered frames with SSIM";
    }
    if (!canVerify(volumeArgs(movie), /mean_volume:/)) {
      return "Cannot measure the audio with volumedetect";
    }
  } finally {
    fs.rmSync(movie, { force: true });
    fs.rmdirSync(dir);
  }
}
