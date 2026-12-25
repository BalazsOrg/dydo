// On Windows animatic starts a program by the full path it finds on PATH, so the fixture puts empty
// stand-ins there and hands the preloaded fakes the bare name they answer to. Elsewhere it changes nothing,
// unless a test tells the scripts they run on Windows.
import fs from "node:fs";
import os from "node:os";
import path from "node:path";

const windows = process.platform === "win32";
const names = ["ffmpeg", "ffprobe", "espeak", "powershell", "say", "where", "wslpath"];

// The variables to run the scripts with. The folder is outside the project, whose files the tests list.
export function standIns(t, needed = windows) {
  if (!needed) return {};
  const folder = fs.realpathSync.native(fs.mkdtempSync(path.join(os.tmpdir(), "animatic programs ")));
  t.after(() => fs.rmSync(folder, { recursive: true, force: true }));
  for (const name of names) fs.writeFileSync(path.join(folder, `${name}.exe`), "");
  return { STAND_INS: folder, PATH: folder + path.delimiter + process.env.PATH };
}

// Goes into the preload before any fake is set: each start a script makes is handed on by its bare name, and one
// the script itself made without a folder ends the run, even where the script catches what a start throws.
// A fake may call another fake, which gets the bare name.
export const handOn = `
  let faking = 0;
  for (const start of ["spawn", "spawnSync", "execFileSync"]) {
    let current = child[start];
    Object.defineProperty(child, start, {
      configurable: true, enumerable: true, set: fake => { current = fake; },
      get: () => {
        const fake = current;
        return (command, ...rest) => {
          if (!faking && ${JSON.stringify(names)}.includes(command.replace(/\\.exe$/i, ""))) {
            fs.writeSync(2, "started by its bare name: " + command + "\\n");
            process.exit(97);
          }
          faking++;
          try {
            return fake(path.dirname(command) === process.env.STAND_INS ? path.basename(command, ".exe") : command, ...rest);
          } finally {
            faking--;
          }
        };
      },
    });
  }
`;

export const bareNames = windows ? handOn : "";

// The fake voice commands are matched as they are written, "synthesize {out}", but sh is given each value in a
// variable. This hands a fake the line with the value in it.
export const asWritten = windows ? "" : `
  {
    let current = child.spawn;
    const written = command => String(command).replace(/^unset _animatic_out; _animatic_out=('.*')\\nsynthesize "\\$\\{_animatic_out\\}"$/s, "synthesize $1");
    Object.defineProperty(child, "spawn", {
      configurable: true, enumerable: true, set: fake => { current = fake; },
      get: () => {
        const fake = current;
        return (command, ...rest) => fake(written(command), ...rest);
      },
    });
  }
`;
