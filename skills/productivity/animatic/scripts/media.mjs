import { spawnSync } from "node:child_process";
import { fileURLToPath } from "node:url";

export const FPS = 30;

// The MP4 on stdout must be fragmented because a pipe cannot seek.
// The actual stitched file keeps faststart for playback during download.
export function encodeArgs(list, track, frames, keys, out) {
  const output = out === "pipe:1" ? ["frag_keyframe+empty_moov", "-f", "mp4", out] : ["+faststart", out];
  return ["-y", "-hide_banner", "-v", "error", "-f", "concat", "-safe", "0", "-i", list, "-i", track,
    "-map", "0:v", "-map", "1:a", "-vf", `setsar=1,format=yuv420p,fps=${FPS}`, "-frames:v", String(frames),
    "-c:v", "libx264", "-preset", "superfast", "-tune", "stillimage", "-crf", "26", "-g", String(10 * FPS), "-force_key_frames", keys,
    "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "128k", "-ac", "1", "-t", (frames / FPS).toFixed(6),
    "-movflags", ...output];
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
    "-v", "error", "-show_entries", "stream=codec_type,codec_name", "-of", "json", "pipe:0",
  ], { input, encoding: "utf8" });
  if (probe.status !== 0) return false;
  try {
    const { streams } = JSON.parse(probe.stdout);
    return streams.some(s => s.codec_type === "video" && s.codec_name === "h264")
      && streams.some(s => s.codec_type === "audio" && s.codec_name === "aac");
  } catch {
    return false;
  }
}

function canVerify(input, args, expected) {
  const result = spawnSync("ffmpeg", ["-hide_banner", "-nostats", ...args], { input, encoding: "utf8" });
  return result.status === 0 && expected.test(result.stdout + result.stderr);
}

// The shipped three-frame sample exercises the same inputs and verification
// filters as build. Keep the output in memory and leave the working tree alone.
export function checkMedia() {
  const list = fileURLToPath(new URL("../probe/frames.ffconcat", import.meta.url));
  const wav = fileURLToPath(new URL("../probe/track.wav", import.meta.url));
  const movie = spawnSync("ffmpeg", encodeArgs(list, wav, 3, "0.0000", "pipe:1"));
  if (movie.status !== 0 || !movie.stdout?.length || !hasStreams(movie.stdout)) {
    return "Cannot verify PNG concat, WAV, libx264 and AAC in MP4";
  }
  if (!canVerify(movie.stdout, comparisonArgs("pipe:0", list, "eq(n\\,0)"), /All:/)) {
    return "Cannot verify the rendered frames with SSIM";
  }
  if (!canVerify(movie.stdout, volumeArgs("pipe:0"), /mean_volume:/)) {
    return "Cannot measure the audio with volumedetect";
  }
}
