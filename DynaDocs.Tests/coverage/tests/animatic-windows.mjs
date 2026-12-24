// On Windows animatic starts a program by the full path it finds on PATH, so the fixture puts empty
// stand-ins there and hands the preloaded fakes the bare name they answer to. Elsewhere it changes nothing.
import path from "node:path";

const windows = process.platform === "win32";

export function standIns(put, file) {
  if (!windows) return {};
  for (const name of ["ffmpeg", "ffprobe", "espeak", "powershell", "where"]) put(`programs/${name}.exe`, "");
  return { PATH: file("programs") + path.delimiter + process.env.PATH };
}

// Goes into the preload before any fake is set: each start a script makes is handed on by its bare name.
export const bareNames = !windows ? "" : `
  for (const start of ["spawn", "spawnSync", "execFileSync"]) {
    let current = child[start];
    Object.defineProperty(child, start, {
      configurable: true, enumerable: true, set: fake => { current = fake; },
      get: () => {
        const fake = current;
        return (command, ...rest) => fake(path.dirname(command) === path.resolve("programs") ? path.basename(command, ".exe") : command, ...rest);
      },
    });
  }
`;
