import fs from "node:fs";
import os from "node:os";
import path from "node:path";

const windows = process.platform === "win32";
const names = ["ffmpeg", "ffprobe", "espeak", "powershell", "say", "where", "wslpath"];

export function standIns(t, needed = windows) {
  if (!needed) return {};
  const folder = fs.realpathSync.native(fs.mkdtempSync(path.join(os.tmpdir(), "animatic programs ")));
  t.after(() => fs.rmSync(folder, { recursive: true, force: true }));
  for (const name of names) fs.writeFileSync(path.join(folder, `${name}.exe`), "");
  return { STAND_INS: folder, PATH: folder + path.delimiter + process.env.PATH };
}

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
