// QUIRK(Windows): a bare program name starts one from the current folder before PATH, and that folder may be anybody's.
import { spawnSync } from "node:child_process";
import fs from "node:fs";
import path from "node:path";
import { shPlaces } from "./sh-places.mjs";

const windows = process.platform === "win32";
const started = { ...process.env };

const FULL_PATH = /^(?:[a-z]:[\\/]|[\\/]{2})/i;
const folders = () => (process.env.PATH ?? "").split(";").map(folder => folder.replaceAll('"', "")).filter(folder => FULL_PATH.test(folder));

export function program(name) {
  if (!windows) return name;
  const found = folders().map(folder => path.join(folder, `${name}.exe`)).find(file => fs.existsSync(file));
  if (!found) throw Error(`${name} is not on PATH`);
  return found;
}

function shellEnvironment() {
  const env = Object.entries(started).filter(([name]) => name.toUpperCase() !== "PATH");
  return { ...Object.fromEntries(env), PATH: folders().join(";"), NoDefaultCurrentDirectoryInExePath: "1" };
}

export const shellOptions = () => !windows ? { shell: true, env: started } : {
  shell: path.join(process.env.SystemRoot ?? "C:\\Windows", "System32", "cmd.exe"), env: shellEnvironment(),
};

export function onPath(bin) {
  if (!windows) return spawnSync("sh", ["-c", 'command -v "$1"', "sh", bin], { stdio: "ignore" }).status === 0;
  if (/[\\/:]/.test(bin)) return ["", ...(process.env.PATHEXT ?? ".EXE").split(";")].some(end => fs.existsSync(bin + end));
  return spawnSync(program("where"), [`$PATH:${bin}`], { stdio: "ignore", env: shellEnvironment() }).status === 0;
}

function afterCmd(text) {
  let quoted = false, handed = "";
  for (const [token] of text.matchAll(/\^.|./gs)) {
    if (!quoted && token.length === 2) handed += token[1];
    else {
      handed += token;
      if (token.endsWith('"')) quoted = !quoted;
    }
  }
  return { handed, quoted };
}

function programQuoted(text, older) {
  let quoted = false, slashes = 0;
  for (let i = 0; i < text.length; i++) {
    if (text[i] === '"' && slashes % 2 === 0) {
      if (quoted && text[i + 1] === '"') {
        i++;
        quoted = !older;
      } else quoted = !quoted;
    }
    slashes = text[i] === "\\" ? slashes + 1 : 0;
  }
  return quoted;
}

const QUOTE = /["\u02ba\u030e\u301d\u301e\uff02]/g;
const ESCAPE = /[\\\u00a5\u20a9\u2216\uff3c]*[\u00a5\u20a9\u2216\uff3c]\\*(?=%|$)/g;

const spoken = text => text.replace(/[\r\n]+/g, " ").replace(QUOTE, "'").replace(ESCAPE, "$& ");

export function checkPathArgument(value, wayOut) {
  if (!windows || (value.search(QUOTE) < 0 && value.search(ESCAPE) < 0)) return;
  throw Error(`a voice on Windows cannot safely be given the path ${value}. ${wayOut}`);
}

function cmdWord(value, quoted) {
  const word = value.replace(/(\\*)%/g, '$1$1"^%"').replace(/\\+$/, "$&$&");
  return quoted ? word : `"${word}"`;
}

const shWord = value => `'${value.replace(/'/g, "'\\''")}'`;

const misplaced = (name, problem) => Error(`${name} in --tts-command ${problem}`);
const example = name => name === "{out}" ? "-o {out}.wav" : "--text {text}";

function held(before, after) {
  const { handed, quoted } = afterCmd(before);
  const line = handed + (quoted ? "x" : '"x');
  if (!quoted && /^(?:\^?"|\{(?:out|text)\})/.test(after)) return false;
  return [false, true].every(older => programQuoted(line, older)) && !/[\\^]$/.test(before);
}

function fill(name, value, before, after) {
  if (!held(before, after)) {
    throw misplaced(name, `would not reach the voice program as one argument where it stands. It is quoted for the shell already: write it on its own, as in ${example(name)}, or between plain double quotes, as in "${name}": not between \\" or ^", not against a quote or another placeholder, and with no \\ or ^ right before it`);
  }
  if (name === "{out}") checkPathArgument(value, "Put this animatic elsewhere with --to <folder>");
  return cmdWord(name === "{text}" ? spoken(value) : value, afterCmd(before).quoted);
}

const variable = name => `_animatic_${name.slice(1, -1)}`;

function fillForSh(command, values) {
  const places = shPlaces(command);
  const used = new Set();
  const body = command.replace(/\{(?:out|text)\}/g, name => {
    const { why, quoted } = places.shift();
    if (why) {
      throw misplaced(name, `cannot stand there: ${why.replaceAll("{x}", name)}`);
    }
    used.add(name);
    return quoted ? `\${${variable(name)}}` : `"\${${variable(name)}}"`;
  });
  if (!used.size) return command;
  const set = [...used].map(name => `${variable(name)}=${shWord(values[name.slice(1, -1)])}`);
  return `unset ${[...used].map(variable).join(" ")}; ${set.join(" ")}\n${body}`;
}

export const fillCommand = (command, values) => !windows ? fillForSh(command, values)
  : command.replace(/\{(?:out|text)\}/g, (name, at) => fill(name, values[name.slice(1, -1)], command.slice(0, at), command.slice(at + name.length)));
