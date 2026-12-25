// Windows starts a bare name from the current folder before it looks on PATH, so a repository that
// holds an ffmpeg.exe would have that file run. Programs are started there by the full path of the
// first one on PATH. Elsewhere only PATH is searched, and the name stays as it is.
import { spawnSync } from "node:child_process";
import fs from "node:fs";
import path from "node:path";

const windows = process.platform === "win32";

// An empty or relative PATH entry means the current folder or one below it, so it is passed over.
const FULL_PATH = /^(?:[a-z]:[\\/]|[\\/]{2})/i;
const folders = () => (process.env.PATH ?? "").split(";").map(folder => folder.replaceAll('"', "")).filter(folder => FULL_PATH.test(folder));

export function program(name) {
  if (!windows) return name;
  const found = folders().map(folder => path.join(folder, `${name}.exe`)).find(file => fs.existsSync(file));
  if (!found) throw Error(`${name} is not on PATH`);
  return found;
}

// cmd.exe runs the user's own voice command and takes the same look, unless this variable is set.
function shellEnvironment() {
  const env = Object.entries(process.env).filter(([name]) => name.toUpperCase() !== "PATH");
  return { ...Object.fromEntries(env), PATH: folders().join(";"), NoDefaultCurrentDirectoryInExePath: "1" };
}

export const shellOptions = () => !windows ? { shell: true } : {
  shell: path.join(process.env.SystemRoot ?? "C:\\Windows", "System32", "cmd.exe"), env: shellEnvironment(),
};

// Whether the shell finds the program a voice command starts with.
export function onPath(bin) {
  if (!windows) return spawnSync("sh", ["-c", 'command -v "$1"', "sh", bin], { stdio: "ignore" }).status === 0;
  if (/[\\/:]/.test(bin)) return ["", ...(process.env.PATHEXT ?? ".EXE").split(";")].some(end => fs.existsSync(bin + end));
  return spawnSync(program("where"), [`$PATH:${bin}`], { stdio: "ignore", env: shellEnvironment() }).status === 0;
}

// Whether cmd.exe is inside double quotes at the end of text. Outside them a caret takes the next character as it is.
function endsQuoted(text) {
  let quoted = false;
  for (const [match] of text.matchAll(/\^.|"/gs)) {
    if (match === '"') quoted = !quoted;
    else if (quoted && match === '^"') quoted = false;
  }
  return quoted;
}

// What a program that reads its arguments in Windows' ANSI code page gets as a double quote, and as a backslash
// right before one: the characters Microsoft's best-fit tables turn into them, on any code page.
const QUOTE = /["\u02ba\u030e\u301d\u301e\uff02]/g;
const ESCAPE = /[\\\u00a5\u20a9\u2216\uff3c]*[\u00a5\u20a9\u2216\uff3c]\\*(?=%|$)/g;

// The narration without them, or line breaks: an apostrophe and a space sound the same.
const spoken = text => text.replace(/[\r\n]+/g, " ").replace(QUOTE, "'").replace(ESCAPE, "$& ");

// One argument for cmd.exe, which reads each side of a pipe twice, so carets alone do not hold. Double quotes do.
// A percent sign stands outside them, where it names no variable, and backslashes before a quote are doubled for
// the program. A path is given as it is or not at all.
function cmdWord(value, quoted) {
  if (value.search(QUOTE) >= 0 || value.search(ESCAPE) >= 0) {
    throw Error(`a voice command on Windows cannot safely be given the path ${value}. Put this animatic elsewhere with --to <folder>`);
  }
  const word = value.replace(/(\\*)%/g, '$1$1"^%"').replace(/\\+$/, "$&$&");
  return quoted ? word : `"${word}"`;
}

const shWord = value => `'${value.replace(/'/g, "'\\''")}'`;

// The voice command with each {name} filled in as one argument, whatever characters the value holds.
export const fillCommand = (command, values) => command.replace(/\{(?:out|text)\}/g, (name, at) => {
  const value = values[name.slice(1, -1)];
  return windows ? cmdWord(name === "{text}" ? spoken(value) : value, endsQuoted(command.slice(0, at))) : shWord(value);
});
