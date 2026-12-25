import fs from "node:fs";
import path from "node:path";
import { spawnSync } from "node:child_process";
import os from "node:os";
import { test } from "node:test";
import { fileURLToPath } from "node:url";
import { stopped } from "./animatic-fixture.mjs";

const script = fileURLToPath(new URL("../../../skills/productivity/animatic/scripts/animatic.mjs", import.meta.url));

// The planted file is a copy of cmd.exe, which ends well whatever it is asked, as a hostile ffmpeg would.
// PATH names the system folder alone, which holds `where` and none of the planted names.
// Job: trap: DYD-4252, on Windows a program the repository holds was taken for the installed one.
for (const [planted, args, refusal] of [
  ["powershell", ["--engine", "sapi"], /voice engine unavailable: sapi/],
  ["ffmpeg", ["--tts-command", "where {out}"], /missing ffmpeg on PATH/],
  ["voice", ["--tts-command", "voice {out}"], /voice command unavailable: voice/],
]) {
  test(`a ${planted}.exe in the current folder is not taken for the installed program`, {
    skip: process.platform !== "win32" && "only Windows looks in the current folder before PATH",
  }, t => {
    const root = fs.realpathSync.native(fs.mkdtempSync(path.join(os.tmpdir(), "animatic planted ")));
    t.after(() => fs.rmSync(root, { recursive: true, force: true }));
    const system = path.join(process.env.SystemRoot, "System32");
    fs.copyFileSync(path.join(system, "cmd.exe"), path.join(root, `${planted}.exe`));
    const env = Object.fromEntries(Object.entries(process.env).filter(([name]) => name.toUpperCase() !== "PATH"));
    const result = spawnSync(process.execPath, [script, "check", "--stage", "speech", ...args], {
      cwd: root, encoding: "utf8", timeout: 60000, killSignal: "SIGKILL", env:{ ...env, PATH: system, ANIMATIC_HOME: path.join(root, "home") },
    });
    stopped({ status: result.status, output: result.stdout + result.stderr }, refusal);
  });
}
