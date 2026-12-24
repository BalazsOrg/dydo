// Windows starts a bare name from the current folder before it looks on PATH, so a repository that
// holds an ffmpeg.exe would have that file run. Programs are started there by the full path of the
// first one on PATH. Elsewhere only PATH is searched, and the name stays as it is.
import fs from "node:fs";
import path from "node:path";

// An empty or relative PATH entry means the current folder or one below it, so it is passed over.
const FULL_PATH = /^(?:[a-z]:[\\/]|[\\/]{2})/i;

export function program(name) {
  if (process.platform !== "win32") return name;
  const found = (process.env.PATH ?? "").split(";").map(folder => folder.replaceAll('"', ""))
    .filter(folder => FULL_PATH.test(folder)).map(folder => path.join(folder, `${name}.exe`))
    .find(file => fs.existsSync(file));
  if (!found) throw Error(`${name} is not on PATH`);
  return found;
}

// cmd.exe, which runs the user's own voice command, takes the same look unless this is set.
export const shellEnvironment = () => ({ ...process.env, NoDefaultCurrentDirectoryInExePath: "1" });
