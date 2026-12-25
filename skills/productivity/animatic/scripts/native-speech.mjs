import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { spawnSync } from "node:child_process";
import { pcm, SR, withScratch } from "./media.mjs";
import { program } from "./programs.mjs";
import { flags, verb, ttsKey } from "./toolchain.mjs";

// A tenth of a second of mono 16-bit AIFF, as written by macOS say.
// The sample rate in COMM is an 80-bit extended float (22050 Hz).
function aiff() {
  const frames = 2205;
  const data = Buffer.alloc(54 + frames * 2);
  data.write("FORM");
  data.writeUInt32BE(data.length - 8, 4);
  data.write("AIFFCOMM", 8);
  data.writeUInt32BE(18, 16);
  data.writeUInt16BE(1, 20);
  data.writeUInt32BE(frames, 22);
  data.writeUInt16BE(16, 26);
  data.write("400dac44000000000000", 28, "hex");
  data.write("SSND", 38);
  data.writeUInt32BE(data.length - 46, 42);
  return data;
}

export function checkJobParent(dir) {
  if (flags.stage === "render" || verb === "render" || verb === "screenshot" || flags["tts-command"]) return;
  const engine = ttsKey().split(":")[0];
  const wsl = process.env.WSL_DISTRO_NAME || process.env.WSL_INTEROP || /microsoft/i.test(os.release());
  if (engine === "sapi" && wsl) {
    const result = spawnSync(program("wslpath"), ["-w", dir], { encoding: "utf8" });
    if (result.status !== 0 || !result.stdout?.trim()) throw Error("SAPI needs working wslpath translation on WSL.");
  }
}

export async function checkNativeSpeech() {
  if (flags.stage === "render" || verb === "render" || verb === "screenshot" || flags["tts-command"]) return;
  checkJobParent(os.tmpdir());
  if (ttsKey().startsWith("say:")) {
    await withScratch(dir => {
      const source = path.join(dir, "source.aiff");
      const wav = path.join(dir, "converted.wav");
      fs.writeFileSync(source, aiff());
      const result = spawnSync(program("ffmpeg"), ["-v", "error", "-i", source, "-ac", "1", "-ar", String(SR), "-c:a", "pcm_s16le", wav]);
      if (result.status !== 0 || !fs.existsSync(wav) || pcm(wav)?.length !== SR / 5) {
        throw Error("macOS say needs ffmpeg AIFF to 48 kHz mono WAV conversion.");
      }
    });
  }
}
