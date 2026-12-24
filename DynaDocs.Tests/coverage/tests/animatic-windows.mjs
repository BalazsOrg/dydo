// On Windows animatic starts a program by the full path it finds on PATH, so the fixture puts empty
// stand-ins there and hands the preloaded fakes the bare name they answer to. Elsewhere it changes nothing.
import fs from "node:fs";
import os from "node:os";
import path from "node:path";

const windows = process.platform === "win32";

// The variables to run the scripts with. The folder is outside the project, whose files the tests list.
export function standIns(t) {
  if (!windows) return {};
  const folder = fs.realpathSync.native(fs.mkdtempSync(path.join(os.tmpdir(), "animatic programs ")));
  t.after(() => fs.rmSync(folder, { recursive: true, force: true }));
  for (const name of ["ffmpeg", "ffprobe", "espeak", "powershell", "where"]) fs.writeFileSync(path.join(folder, `${name}.exe`), "");
  return { PATH: folder + path.delimiter + process.env.PATH };
}

// Goes into the preload before any fake is set: each start a script makes is handed on by its bare name.
export const bareNames = !windows ? "" : `
  const [programs] = process.env.PATH.split(path.delimiter);
  for (const start of ["spawn", "spawnSync", "execFileSync"]) {
    let current = child[start];
    Object.defineProperty(child, start, {
      configurable: true, enumerable: true, set: fake => { current = fake; },
      get: () => {
        const fake = current;
        return (command, ...rest) => fake(path.dirname(command) === programs ? path.basename(command, ".exe") : command, ...rest);
      },
    });
  }
`;
