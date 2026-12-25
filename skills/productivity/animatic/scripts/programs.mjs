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

// What cmd.exe hands a program for text, and whether cmd.exe is inside double quotes after it. Outside its
// quotes it takes a caret away and the next character as it is.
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

// Whether the program is inside quotes after text. To it \" is a character, and "" inside quotes is one too,
// which also ends the quotes in an older C runtime.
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

// What sh has open after text, innermost last: quotes, brackets, backquotes, a comment. Null after a
// here-document or $'…', which are read by rules of their own.
function openInShell(text) {
  const open = [];
  const toggle = mark => open.at(-1) === mark ? open.pop() : open.push(mark);
  // The token before, past any line continuation: only after a blank or an operator does # open a comment.
  let before = "";
  for (const [token] of text.matchAll(/\\.|\$\(|\$'|<<<|<<|./gs)) {
    const inside = open.at(-1), previous = before;
    if (token !== "\\\n") before = token;
    if (inside === "'" || inside === "#") {
      if (token.endsWith(inside === "'" ? "'" : "\n")) open.pop();
    } else if (token === '"' || token === "`") toggle(token);
    else if (token === "$(") open.push("(");
    else if (inside === '"') continue;
    else if (token === "<<" || token === "$'") return null;
    else if (token === "'" || token === "(") open.push(token);
    else if (token === ")" && inside === "(") open.pop();
    else if (token === "#" && /^(?:\$\(|[\s;&|()<>])?$/.test(previous)) open.push("#");
  }
  return open;
}

// What a program that reads its arguments in Windows' ANSI code page gets as a double quote, and as a backslash
// right before one: the characters Microsoft's best-fit tables turn into them, on any code page.
const QUOTE = /["\u02ba\u030e\u301d\u301e\uff02]/g;
const ESCAPE = /[\\\u00a5\u20a9\u2216\uff3c]*[\u00a5\u20a9\u2216\uff3c]\\*(?=%|$)/g;

// The narration without them, or line breaks: an apostrophe and a space sound the same.
const spoken = text => text.replace(/[\r\n]+/g, " ").replace(QUOTE, "'").replace(ESCAPE, "$& ");

// A path is given to a Windows program as it is or not at all.
export function checkPathArgument(value, wayOut) {
  if (!windows || (value.search(QUOTE) < 0 && value.search(ESCAPE) < 0)) return;
  throw Error(`a voice on Windows cannot safely be given the path ${value}. ${wayOut}`);
}

// One argument for cmd.exe, which reads each side of a pipe twice, so carets alone do not hold. Double quotes do.
// A percent sign stands outside them, where it names no variable, and backslashes before a quote are doubled for
// the program.
function cmdWord(value, quoted) {
  const word = value.replace(/(\\*)%/g, '$1$1"^%"').replace(/\\+$/, "$&$&");
  return quoted ? word : `"${word}"`;
}

const shWord = value => `'${value.replace(/'/g, "'\\''")}'`;

function misplaced(name) {
  const example = name === "{out}" ? "-o {out}.wav" : "--text {text}";
  const form = windows
    ? `write it on its own, as in ${example}, or between plain double quotes, as in "${name}": not between \\" or ^", not against a quote or another placeholder, and with no \\ or ^ right before it`
    : `write it outside quotes, comments and here-documents, as in ${example}, with no \\ or $ right before it`;
  return Error(`${name} in --tts-command would not reach the voice program as one argument where it stands. It is quoted for the shell already: ${form}`);
}

// Whether what stands before and after a placeholder leaves it to be read as one argument.
function held(before, after) {
  // sh takes a line continuation out before it reads the words, so one that follows no blank could join a $ to the
  // value's quote, or two < into a here-document.
  if (!windows) return openInShell(before)?.every(mark => mark === "(") && !/[\\$]$|[^ \t]\\\n/.test(before);
  const { handed, quoted } = afterCmd(before);
  // The value, in quotes of its own where the command gives none, must stand inside quotes for the program too.
  const line = handed + (quoted ? "x" : '"x');
  // A quote right after those, the next placeholder's own included, would make "" and change how the rest is read.
  if (!quoted && /^(?:\^?"|\{(?:out|text)\})/.test(after)) return false;
  return [false, true].every(older => programQuoted(line, older)) && !/[\\^]$/.test(before);
}

// One placeholder of a voice command: filled in where it stands, or refused.
function fill(name, value, before, after) {
  if (!held(before, after)) throw misplaced(name);
  if (!windows) return shWord(value);
  if (name === "{out}") checkPathArgument(value, "Put this animatic elsewhere with --to <folder>");
  return cmdWord(name === "{text}" ? spoken(value) : value, afterCmd(before).quoted);
}

// The voice command with each {name} filled in as one argument, whatever characters the narration holds.
export const fillCommand = (command, values) => command.replace(/\{(?:out|text)\}/g,
  (name, at) => fill(name, values[name.slice(1, -1)], command.slice(0, at), command.slice(at + name.length)));
